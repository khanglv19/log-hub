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
/// Bộ gửi thông báo: lắng nghe Change Stream của <c>alerts</c>, có cảnh báo mới thì gửi Telegram ngay.
/// Song song, định kỳ quét các tin còn chờ hoặc gửi lỗi để gửi lại (backoff tăng dần, tối đa N lần).
/// Mỗi tin được "nhận việc" bằng một lệnh cập nhật nguyên tử nên không bao giờ gửi trùng.
/// </summary>
internal sealed class AlertNotifier(
    IMongoDatabase database,
    ITelegramClient telegram,
    IOptions<AlertingOptions> options,
    TimeProvider clock,
    ILogger<AlertNotifier> logger) : BackgroundService
{
    private static readonly TimeSpan StuckAfter = TimeSpan.FromMinutes(2);

    private readonly IMongoCollection<AlertDocument> _alerts = database.GetCollection<AlertDocument>(CollectionNames.Alerts);
    private readonly AlertingOptions _options = options.Value;
    private readonly TimeZoneInfo _timeZone = options.Value.ResolveTimeZone();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        await Task.WhenAll(WatchLoopAsync(stoppingToken), SweepLoopAsync(stoppingToken));
    }

    private async Task WatchLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var pipeline = new EmptyPipelineDefinition<ChangeStreamDocument<AlertDocument>>()
                    .Match(new BsonDocumentFilterDefinition<ChangeStreamDocument<AlertDocument>>(new BsonDocument
                    {
                        { "operationType", "insert" },
                        { "fullDocument.notification.status", (int)NotificationStatus.Pending },
                    }));
                using var cursor = await _alerts.WatchAsync(pipeline, new ChangeStreamOptions { MaxAwaitTime = TimeSpan.FromSeconds(5) }, ct);
                while (await cursor.MoveNextAsync(ct))
                    foreach (var change in cursor.Current)
                        await TrySendAsync(change.DocumentKey["_id"].AsObjectId, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // Lỡ mất sự kiện trong lúc kết nối lại cũng không sao: vòng quét sẽ gửi bù.
                logger.LogError(ex, "Change stream của alerts lỗi, kết nối lại sau 5 giây");
                await DelayAsync(TimeSpan.FromSeconds(5), ct);
            }
        }
    }

    private async Task SweepLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var now = clock.GetUtcNow().UtcDateTime;
                var ids = await _alerts.Find(DueFilter(now)).SortBy(a => a.FiredAt).Limit(100).Project(a => a.Id).ToListAsync(ct);
                foreach (var id in ids)
                    await TrySendAsync(id, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Lỗi khi quét cảnh báo chưa gửi");
            }
            await DelayAsync(_options.RetrySweepInterval, ct);
        }
    }

    /// <summary>Các tin cần gửi: đang chờ, lỗi đã tới giờ thử lại, hoặc bị kẹt ở "đang gửi" (tiến trình chết giữa chừng).</summary>
    private static FilterDefinition<AlertDocument> DueFilter(DateTime now)
    {
        var f = Builders<AlertDocument>.Filter;
        return f.Or(
            f.Eq(a => a.Notification.Status, NotificationStatus.Pending),
            f.And(f.Eq(a => a.Notification.Status, NotificationStatus.Failed), f.Lte(a => a.Notification.NextAttemptAt, now)),
            f.And(f.Eq(a => a.Notification.Status, NotificationStatus.Sending), f.Lt(a => a.Notification.ClaimedAt, now - StuckAfter)));
    }

    internal async Task TrySendAsync(ObjectId id, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var alert = await _alerts.FindOneAndUpdateAsync(
            Builders<AlertDocument>.Filter.Eq(a => a.Id, id) & DueFilter(now),
            Builders<AlertDocument>.Update
                .Set(a => a.Notification.Status, NotificationStatus.Sending)
                .Set(a => a.Notification.ClaimedAt, now)
                .Inc(a => a.Notification.Attempts, 1),
            new FindOneAndUpdateOptions<AlertDocument> { ReturnDocument = ReturnDocument.After },
            ct);
        if (alert is null)
            return; // Tiến trình khác đã nhận, hoặc không còn cần gửi.

        TestResultDto result;
        if (string.IsNullOrWhiteSpace(alert.TelegramChatId))
            result = new TestResultDto(false, "Luật không có chat Telegram.");
        else
            result = await telegram.SendMessageAsync(alert.TelegramChatId, AlertMessageFormatter.Format(alert, _options.DashboardUrl, _timeZone), ct);

        var update = Builders<AlertDocument>.Update;
        UpdateDefinition<AlertDocument> change;
        if (result.Ok)
        {
            change = update.Set(a => a.Notification.Status, NotificationStatus.Sent)
                .Set(a => a.Notification.SentAt, clock.GetUtcNow().UtcDateTime)
                .Unset(a => a.Notification.LastError)
                .Unset(a => a.Notification.NextAttemptAt);
            logger.LogInformation("Đã gửi cảnh báo {Rule} qua Telegram", alert.RuleName);
        }
        else if (alert.Notification.Attempts >= _options.MaxSendAttempts)
        {
            change = update.Set(a => a.Notification.Status, NotificationStatus.Failed)
                .Set(a => a.Notification.LastError, result.Error)
                .Unset(a => a.Notification.NextAttemptAt);
            logger.LogError("Bỏ cuộc gửi cảnh báo {Rule} sau {Attempts} lần: {Error}", alert.RuleName, alert.Notification.Attempts, result.Error);
        }
        else
        {
            var backoff = TimeSpan.FromSeconds(30 * Math.Pow(2, alert.Notification.Attempts - 1));
            change = update.Set(a => a.Notification.Status, NotificationStatus.Failed)
                .Set(a => a.Notification.LastError, result.Error)
                .Set(a => a.Notification.NextAttemptAt, clock.GetUtcNow().UtcDateTime + backoff);
            logger.LogWarning("Gửi cảnh báo {Rule} lỗi (lần {Attempts}), thử lại sau {Backoff}: {Error}",
                alert.RuleName, alert.Notification.Attempts, backoff, result.Error);
        }
        await _alerts.UpdateOneAsync(a => a.Id == id, change, cancellationToken: CancellationToken.None);
    }

    private Task DelayAsync(TimeSpan delay, CancellationToken ct) =>
        Task.Delay(delay, clock, ct).ContinueWith(_ => { }, TaskScheduler.Default);
}
