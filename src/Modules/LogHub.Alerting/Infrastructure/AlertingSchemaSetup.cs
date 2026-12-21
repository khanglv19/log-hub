using LogHub.Alerting.Domain;
using LogHub.Shared.Mongo;
using MongoDB.Driver;

namespace LogHub.Alerting.Infrastructure;

internal sealed class AlertingSchemaSetup : IMongoSchemaSetup
{
    public async Task EnsureAsync(IMongoDatabase database, CancellationToken ct)
    {
        var alerts = database.GetCollection<AlertDocument>(CollectionNames.Alerts);
        var keys = Builders<AlertDocument>.IndexKeys;
        await alerts.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<AlertDocument>(keys.Descending(a => a.FiredAt), new CreateIndexOptions { Name = "ix_firedAt" }),
            new CreateIndexModel<AlertDocument>(keys.Ascending(a => a.Status).Descending(a => a.FiredAt), new CreateIndexOptions { Name = "ix_status_firedAt" }),
            // Bộ gửi lại chỉ quét các tin đang chờ hoặc lỗi.
            new CreateIndexModel<AlertDocument>(
                keys.Ascending(a => a.Notification.Status).Ascending(a => a.Notification.NextAttemptAt),
                new CreateIndexOptions { Name = "ix_notification" }),
            new CreateIndexModel<AlertDocument>(keys.Ascending(a => a.ExpireAt), new CreateIndexOptions { Name = "ttl_expireAt", ExpireAfter = TimeSpan.Zero }),
        ], ct);

        var rules = database.GetCollection<AlertRuleDocument>(CollectionNames.AlertRules);
        await rules.Indexes.CreateOneAsync(
            new CreateIndexModel<AlertRuleDocument>(Builders<AlertRuleDocument>.IndexKeys.Ascending(r => r.Name), new CreateIndexOptions { Name = "ix_name" }),
            cancellationToken: ct);
    }
}
