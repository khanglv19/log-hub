using LogHub.Alerting.Domain;
using LogHub.Alerting.Infrastructure;
using LogHub.Shared.Mongo;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LogHub.Alerting.Application;

public sealed class AlertRuleService
{
    private readonly IMongoCollection<AlertRuleDocument> _rules;
    private readonly RuleCache _cache;
    private readonly ITelegramClient _telegram;
    private readonly TimeProvider _clock;

    internal AlertRuleService(IMongoDatabase database, RuleCache cache, ITelegramClient telegram, TimeProvider clock)
    {
        _rules = database.GetCollection<AlertRuleDocument>(CollectionNames.AlertRules);
        _cache = cache;
        _telegram = telegram;
        _clock = clock;
    }

    public async Task<IReadOnlyList<AlertRuleDto>> ListAsync(CancellationToken ct) =>
        (await _rules.Find(FilterDefinition<AlertRuleDocument>.Empty).SortBy(r => r.Name).ToListAsync(ct)).Select(ToDto).ToList();

    public async Task<AlertRuleDto?> GetAsync(string id, CancellationToken ct) =>
        ObjectId.TryParse(id, out var oid) && await _rules.Find(r => r.Id == oid).FirstOrDefaultAsync(ct) is { } rule ? ToDto(rule) : null;

    public async Task<AlertRuleDto> CreateAsync(AlertRuleRequest r, CancellationToken ct)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var rule = new AlertRuleDocument { Id = ObjectId.GenerateNewId(), CreatedAt = now };
        Apply(rule, r, now);
        await _rules.InsertOneAsync(rule, cancellationToken: ct);
        _cache.Invalidate();
        return ToDto(rule);
    }

    public async Task<AlertRuleDto?> UpdateAsync(string id, AlertRuleRequest r, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out var oid) || await _rules.Find(x => x.Id == oid).FirstOrDefaultAsync(ct) is not { } rule)
            return null;
        Apply(rule, r, _clock.GetUtcNow().UtcDateTime);
        // Không ghi đè lastFiredAt: bộ đánh giá có thể vừa cập nhật nó.
        await _rules.UpdateOneAsync(x => x.Id == oid, Builders<AlertRuleDocument>.Update
            .Set(x => x.Name, rule.Name).Set(x => x.Enabled, rule.Enabled).Set(x => x.App, rule.App).Set(x => x.Env, rule.Env)
            .Set(x => x.MinLevel, rule.MinLevel).Set(x => x.Contains, rule.Contains).Set(x => x.Threshold, rule.Threshold)
            .Set(x => x.WindowMinutes, rule.WindowMinutes).Set(x => x.CooldownMinutes, rule.CooldownMinutes)
            .Set(x => x.TelegramChatId, rule.TelegramChatId).Set(x => x.UpdatedAt, rule.UpdatedAt), cancellationToken: ct);
        _cache.Invalidate();
        return ToDto(rule);
    }

    /// <summary>Luật là cấu hình (không phải chứng từ) nên được xóa hẳn; lịch sử cảnh báo đã có vẫn giữ.</summary>
    public async Task<bool> DeleteAsync(string id, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out var oid))
            return false;
        var result = await _rules.DeleteOneAsync(r => r.Id == oid, ct);
        _cache.Invalidate();
        return result.DeletedCount == 1;
    }

    /// <summary>Gửi một tin thử tới chat của luật để kiểm tra bot và chat id.</summary>
    public async Task<TestResultDto> SendTestAsync(string chatId, string ruleName, CancellationToken ct) =>
        await _telegram.SendMessageAsync(chatId.Trim(),
            $"✅ <b>LogHub</b>: tin thử cho luật \"{System.Net.WebUtility.HtmlEncode(ruleName)}\". Chat này sẽ nhận cảnh báo.", ct);

    private static void Apply(AlertRuleDocument rule, AlertRuleRequest r, DateTime now)
    {
        rule.Name = r.Name.Trim();
        rule.Enabled = r.Enabled;
        rule.App = AlertValidation.Clean(r.App);
        rule.Env = AlertValidation.Clean(r.Env);
        rule.MinLevel = r.MinLevel;
        rule.Contains = AlertValidation.Clean(r.Contains);
        rule.Threshold = r.Threshold;
        rule.WindowMinutes = r.WindowMinutes;
        rule.CooldownMinutes = r.CooldownMinutes;
        rule.TelegramChatId = AlertValidation.Clean(r.TelegramChatId);
        rule.UpdatedAt = now;
    }

    internal static AlertRuleDto ToDto(AlertRuleDocument r) => new(
        r.Id.ToString(), r.Name, r.Enabled, r.App, r.Env, r.MinLevel, r.Contains, r.Threshold, r.WindowMinutes,
        r.CooldownMinutes, r.TelegramChatId, r.CreatedAt, r.UpdatedAt, r.LastFiredAt);
}
