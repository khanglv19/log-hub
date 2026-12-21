using LogHub.Alerting.Domain;
using LogHub.Shared.Mongo;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LogHub.Alerting.Application;

public sealed class AlertService(IMongoDatabase database, TimeProvider clock)
{
    private readonly IMongoCollection<AlertDocument> _alerts = database.GetCollection<AlertDocument>(CollectionNames.Alerts);

    /// <summary>Danh sách mới nhất trước; phân trang bằng <paramref name="before"/> (id của dòng cuối trang trước).</summary>
    public async Task<AlertPageDto> ListAsync(string? status, string? before, int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 200);
        var f = Builders<AlertDocument>.Filter;
        var filter = f.Empty;
        if (string.Equals(status, "open", StringComparison.OrdinalIgnoreCase)) filter &= f.Eq(a => a.Status, AlertStatus.Open);
        if (string.Equals(status, "acknowledged", StringComparison.OrdinalIgnoreCase)) filter &= f.Eq(a => a.Status, AlertStatus.Acknowledged);
        if (ObjectId.TryParse(before, out var beforeId)) filter &= f.Lt(a => a.Id, beforeId);

        // _id là ObjectId tăng dần theo thời gian tạo nên sắp theo _id = sắp theo thời điểm kích hoạt.
        var docs = await _alerts.Find(filter).SortByDescending(a => a.Id).Limit(limit + 1).ToListAsync(ct);
        string? next = null;
        if (docs.Count > limit)
        {
            docs.RemoveAt(docs.Count - 1);
            next = docs[^1].Id.ToString();
        }
        var open = await _alerts.CountDocumentsAsync(a => a.Status == AlertStatus.Open, cancellationToken: ct);
        return new AlertPageDto(docs.Select(ToDto).ToList(), next, open);
    }

    public async Task<AlertDto?> GetAsync(string id, CancellationToken ct) =>
        ObjectId.TryParse(id, out var oid) && await _alerts.Find(a => a.Id == oid).FirstOrDefaultAsync(ct) is { } a ? ToDto(a) : null;

    public Task<long> CountOpenAsync(CancellationToken ct) =>
        _alerts.CountDocumentsAsync(a => a.Status == AlertStatus.Open, cancellationToken: ct);

    /// <summary>Đánh dấu "đã xử lý". Trả về null nếu không tìm thấy.</summary>
    public async Task<AlertDto?> AcknowledgeAsync(string id, string user, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out var oid))
            return null;
        var doc = await _alerts.FindOneAndUpdateAsync(
            Builders<AlertDocument>.Filter.Eq(a => a.Id, oid),
            Builders<AlertDocument>.Update
                .Set(a => a.Status, AlertStatus.Acknowledged)
                .Set(a => a.AcknowledgedAt, clock.GetUtcNow().UtcDateTime)
                .Set(a => a.AcknowledgedBy, user),
            new FindOneAndUpdateOptions<AlertDocument> { ReturnDocument = ReturnDocument.After }, ct);
        return doc is null ? null : ToDto(doc);
    }

    /// <summary>Đánh dấu đã xử lý tất cả cảnh báo đang mở.</summary>
    public async Task<long> AcknowledgeAllAsync(string user, CancellationToken ct)
    {
        var result = await _alerts.UpdateManyAsync(a => a.Status == AlertStatus.Open, Builders<AlertDocument>.Update
            .Set(a => a.Status, AlertStatus.Acknowledged)
            .Set(a => a.AcknowledgedAt, clock.GetUtcNow().UtcDateTime)
            .Set(a => a.AcknowledgedBy, user), cancellationToken: ct);
        return result.ModifiedCount;
    }

    internal static AlertDto ToDto(AlertDocument a) => new(
        a.Id.ToString(), a.RuleId.ToString(), a.RuleName, a.FiredAt, a.App, a.Env, a.MinLevel, a.Count, a.Threshold,
        a.WindowMinutes, a.SampleMessage, a.SampleLogId, a.SampleLevel, a.Status.ToString(), a.AcknowledgedAt, a.AcknowledgedBy,
        a.Notification.Status.ToString(), a.Notification.Attempts, a.Notification.LastError);
}
