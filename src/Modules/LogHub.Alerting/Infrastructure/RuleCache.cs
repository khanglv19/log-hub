using LogHub.Alerting.Domain;
using LogHub.Shared.Mongo;
using MongoDB.Driver;

namespace LogHub.Alerting.Infrastructure;

/// <summary>
/// Danh sách luật đang bật, giữ trong bộ nhớ cho bộ đánh giá. Khi người dùng sửa luật, service gọi
/// <see cref="Invalidate"/>; bộ đánh giá thấy <see cref="Version"/> đổi thì nạp lại.
/// </summary>
internal sealed class RuleCache(IMongoDatabase database)
{
    private readonly IMongoCollection<AlertRuleDocument> _rules = database.GetCollection<AlertRuleDocument>(CollectionNames.AlertRules);
    private int _version;

    public int Version => Volatile.Read(ref _version);

    public void Invalidate() => Interlocked.Increment(ref _version);

    public Task<List<AlertRuleDocument>> LoadEnabledAsync(CancellationToken ct) =>
        _rules.Find(r => r.Enabled).ToListAsync(ct);
}
