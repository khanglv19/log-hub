using LogHub.Alerting.Application;
using LogHub.Alerting.Domain;
using LogHub.Shared.Mongo;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LogHub.Alerting.Infrastructure;

/// <summary>
/// Bộ đánh giá cảnh báo (Event-Driven): lắng nghe Change Stream của <c>logs</c>, đếm log khớp từng luật trong cửa sổ trượt,
/// đủ ngưỡng thì ghi một tài liệu vào <c>alerts</c>. Việc gửi Telegram do <see cref="AlertNotifier"/> làm riêng,
/// nên Telegram chậm hay lỗi cũng không làm chậm việc đánh giá.
///
/// Resume token được lưu vào <c>alerting_state</c>: khởi động lại thì đọc tiếp từ chỗ cũ, không bỏ sót log.
/// </summary>
internal sealed class AlertEvaluator(
    IMongoDatabase database,
    RuleCache cache,
    ITelegramClient telegram,
    IOptions<AlertingOptions> options,
    TimeProvider clock,
    ILogger<AlertEvaluator> logger) : BackgroundService
{
    private const string StateId = "evaluator";
    private static readonly TimeSpan TokenSaveInterval = TimeSpan.FromSeconds(2);

    private readonly IMongoCollection<BsonDocument> _logs = database.GetCollection<BsonDocument>(CollectionNames.Logs);
    private readonly IMongoCollection<AlertRuleDocument> _rules = database.GetCollection<AlertRuleDocument>(CollectionNames.AlertRules);
    private readonly IMongoCollection<AlertDocument> _alerts = database.GetCollection<AlertDocument>(CollectionNames.Alerts);
    private readonly IMongoCollection<BsonDocument> _state = database.GetCollection<BsonDocument>(CollectionNames.AlertingState);

    private readonly Dictionary<ObjectId, SlidingWindow> _windows = [];
    private readonly Dictionary<ObjectId, DateTime> _mutedUntil = [];
    private BsonDocument? _token;
    private DateTime _tokenSavedAt;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        _token = await LoadTokenAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var version = cache.Version;
                var rules = await cache.LoadEnabledAsync(stoppingToken);
                SyncWindows(rules);

                if (rules.Count == 0)
                {
                    // Không có luật nào: khỏi mở change stream. Có luật mới thì bắt đầu từ thời điểm đó.
                    _token = null;
                    await SaveTokenAsync(stoppingToken);
                    while (cache.Version == version && !stoppingToken.IsCancellationRequested)
                        await Task.Delay(TimeSpan.FromSeconds(2), clock, stoppingToken);
                    continue;
                }

                await WatchAsync(rules, version, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (MongoCommandException ex) when (ex.Code is 286 or 280 or 260)
            {
                // Resume token quá cũ (oplog đã xoay vòng) hoặc không hợp lệ: đọc tiếp từ hiện tại.
                logger.LogWarning("Không tiếp tục được change stream ({Code}), bắt đầu lại từ thời điểm hiện tại", ex.Code);
                _token = null;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Bộ đánh giá cảnh báo gặp lỗi, thử lại sau 5 giây");
                await Task.Delay(TimeSpan.FromSeconds(5), clock, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
            }
        }

        await SaveTokenAsync(CancellationToken.None, force: true);
    }

    private async Task WatchAsync(List<AlertRuleDocument> rules, int version, CancellationToken ct)
    {
        var minLevel = rules.Min(r => r.MinLevel);
        var match = new BsonDocument("operationType", "insert");
        if (minLevel > 0)
            match["fullDocument.lvl"] = new BsonDocument("$gte", minLevel);

        var pipeline = new EmptyPipelineDefinition<ChangeStreamDocument<BsonDocument>>()
            .Match(new BsonDocumentFilterDefinition<ChangeStreamDocument<BsonDocument>>(match))
            .Project<ChangeStreamDocument<BsonDocument>, ChangeStreamDocument<BsonDocument>, ChangeStreamDocument<BsonDocument>>(
                new BsonDocument
                {
                    { "_id", 1 }, { "operationType", 1 }, { "clusterTime", 1 }, { "ns", 1 }, { "documentKey", 1 },
                    { "fullDocument._id", 1 }, { "fullDocument.app", 1 }, { "fullDocument.env", 1 },
                    { "fullDocument.lvl", 1 }, { "fullDocument.msg", 1 },
                });

        var watchOptions = new ChangeStreamOptions { MaxAwaitTime = TimeSpan.FromSeconds(2), BatchSize = 1000 };
        if (_token is not null)
            watchOptions.ResumeAfter = _token;

        using var cursor = await _logs.WatchAsync(pipeline, watchOptions, ct);
        logger.LogInformation("Bắt đầu đánh giá {Count} luật cảnh báo (mức tối thiểu {MinLevel})", rules.Count, minLevel);

        while (await cursor.MoveNextAsync(ct))
        {
            foreach (var change in cursor.Current)
            {
                var doc = change.FullDocument;
                if (doc is null) continue;
                var log = new LogEvent(
                    doc["_id"].ToString()!,
                    doc.GetValue("app", "").AsString,
                    doc.GetValue("env", "").AsString,
                    doc.GetValue("lvl", 0).ToInt32(),
                    doc.GetValue("msg", "").AsString);
                await EvaluateAsync(rules, log, ct);
            }

            _token = cursor.GetResumeToken();
            await SaveTokenAsync(ct);

            if (cache.Version != version)
                return; // Luật đã đổi: mở lại change stream với bộ luật mới, tiếp từ token hiện tại.
        }
    }

    internal async Task EvaluateAsync(IEnumerable<AlertRuleDocument> rules, LogEvent log, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        foreach (var rule in rules)
        {
            if (!RuleMatcher.Matches(rule, log))
                continue;
            if (!_windows.TryGetValue(rule.Id, out var window))
                _windows[rule.Id] = window = new SlidingWindow(rule.Threshold, TimeSpan.FromMinutes(rule.WindowMinutes));

            var count = window.Add(now);
            if (!window.Reached)
                continue;
            if (_mutedUntil.TryGetValue(rule.Id, out var until) && now < until)
                continue;

            if (await TryFireAsync(rule, count, log, now, ct))
                window.Reset();
        }
    }

    private async Task<bool> TryFireAsync(AlertRuleDocument rule, int count, LogEvent log, DateTime now, CancellationToken ct)
    {
        // Đặt lastFiredAt một cách nguyên tử: nếu đang trong thời gian im lặng thì cập nhật không khớp và không báo.
        var f = Builders<AlertRuleDocument>.Filter;
        var cooldownStart = now.AddMinutes(-rule.CooldownMinutes);
        var claimed = await _rules.FindOneAndUpdateAsync(
            f.Eq(r => r.Id, rule.Id) & f.Eq(r => r.Enabled, true) &
            f.Or(f.Eq(r => r.LastFiredAt, null), f.Lte(r => r.LastFiredAt, cooldownStart)),
            Builders<AlertRuleDocument>.Update.Set(r => r.LastFiredAt, now),
            cancellationToken: ct);

        if (claimed is null)
        {
            var current = await _rules.Find(r => r.Id == rule.Id).Project(r => r.LastFiredAt).FirstOrDefaultAsync(ct);
            _mutedUntil[rule.Id] = (current ?? now).AddMinutes(rule.CooldownMinutes);
            return false;
        }
        _mutedUntil[rule.Id] = now.AddMinutes(rule.CooldownMinutes);

        var chatId = AlertValidation.Clean(rule.TelegramChatId);
        var notification = chatId is null
            ? new NotificationInfo { Status = NotificationStatus.Skipped, LastError = "Luật không có chat Telegram." }
            : !telegram.IsConfigured
                ? new NotificationInfo { Status = NotificationStatus.Skipped, LastError = "Server chưa cấu hình bot Telegram." }
                : new NotificationInfo { Status = NotificationStatus.Pending };

        var alert = new AlertDocument
        {
            Id = ObjectId.GenerateNewId(),
            RuleId = rule.Id,
            RuleName = rule.Name,
            FiredAt = now,
            App = log.App,
            Env = log.Env,
            MinLevel = rule.MinLevel,
            Count = count,
            Threshold = rule.Threshold,
            WindowMinutes = rule.WindowMinutes,
            SampleMessage = log.Message.Length > 2000 ? log.Message[..2000] : log.Message,
            SampleLogId = log.Id,
            SampleLevel = log.Level,
            Status = AlertStatus.Open,
            TelegramChatId = chatId,
            Notification = notification,
            ExpireAt = now.AddDays(options.Value.HistoryDays),
        };
        await _alerts.InsertOneAsync(alert, cancellationToken: ct);
        logger.LogWarning("Cảnh báo {Rule}: {Count} log khớp trong {Window} phút ({App}/{Env})",
            rule.Name, count, rule.WindowMinutes, log.App, log.Env);
        return true;
    }

    private void SyncWindows(List<AlertRuleDocument> rules)
    {
        var byId = rules.ToDictionary(r => r.Id);
        foreach (var id in _windows.Keys.ToList())
        {
            // Luật bị xóa/tắt hoặc đổi ngưỡng, cửa sổ: bỏ cửa sổ cũ để đếm lại theo cấu hình mới.
            if (!byId.TryGetValue(id, out var rule)
                || _windows[id].Threshold != rule.Threshold
                || _windows[id].Window != TimeSpan.FromMinutes(rule.WindowMinutes))
                _windows.Remove(id);
        }
        foreach (var id in _mutedUntil.Keys.Where(id => !byId.ContainsKey(id)).ToList())
            _mutedUntil.Remove(id);
        // Người dùng có thể đã đổi thời gian im lặng: tính lại từ lastFiredAt.
        foreach (var rule in rules)
            _mutedUntil.Remove(rule.Id);
    }

    private async Task<BsonDocument?> LoadTokenAsync(CancellationToken ct)
    {
        var state = await _state.Find(new BsonDocument("_id", StateId)).FirstOrDefaultAsync(ct);
        return state?.GetValue("token", BsonNull.Value) is BsonDocument token ? token : null;
    }

    private async Task SaveTokenAsync(CancellationToken ct, bool force = false)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        if (!force && now - _tokenSavedAt < TokenSaveInterval)
            return;
        _tokenSavedAt = now;
        try
        {
            await _state.ReplaceOneAsync(
                new BsonDocument("_id", StateId),
                new BsonDocument { { "_id", StateId }, { "token", (BsonValue?)_token ?? BsonNull.Value }, { "savedAt", now } },
                new ReplaceOptions { IsUpsert = true }, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Không lưu được resume token của bộ đánh giá cảnh báo");
        }
    }
}
