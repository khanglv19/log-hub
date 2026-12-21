using LogHub.Shared.Logs;
using LogHub.Shared.Mongo;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LogHub.Ingestion.Infrastructure;

/// <summary>Collection logs (thường) và log_metrics (time-series) cùng các index, TTL.</summary>
internal sealed class IngestionSchemaSetup : IMongoSchemaSetup
{
    public static readonly TimeSpan MetricsRetention = TimeSpan.FromDays(90);

    public async Task EnsureAsync(IMongoDatabase database, CancellationToken ct)
    {
        if (!await database.CollectionExistsAsync(CollectionNames.LogMetrics, ct))
        {
            await database.CreateCollectionAsync(CollectionNames.LogMetrics, new CreateCollectionOptions
            {
                TimeSeriesOptions = new TimeSeriesOptions("ts", "meta", TimeSeriesGranularity.Minutes),
                ExpireAfter = MetricsRetention,
            }, ct);
        }

        var logs = database.GetCollection<LogDocument>(CollectionNames.Logs);
        var keys = Builders<LogDocument>.IndexKeys;

        // Theo quy tắc ESR (Equality → Sort → Range): trường so sánh bằng đứng trước, ts (sắp xếp + khoảng) đứng sau.
        await logs.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<LogDocument>(
                keys.Ascending(l => l.App).Ascending(l => l.Env).Descending(l => l.Timestamp).Descending(l => l.Id),
                new CreateIndexOptions { Name = "ix_app_env_ts" }),
            new CreateIndexModel<LogDocument>(
                keys.Ascending(l => l.App).Ascending(l => l.Level).Descending(l => l.Timestamp),
                new CreateIndexOptions { Name = "ix_app_lvl_ts" }),
            new CreateIndexModel<LogDocument>(
                keys.Descending(l => l.Timestamp).Descending(l => l.Id),
                new CreateIndexOptions { Name = "ix_ts" }),
            new CreateIndexModel<LogDocument>(
                keys.Ascending(l => l.TraceId),
                new CreateIndexOptions<LogDocument>
                {
                    Name = "ix_traceId",
                    PartialFilterExpression = Builders<LogDocument>.Filter.Type(l => l.TraceId, BsonType.String),
                }),
            new CreateIndexModel<LogDocument>(
                keys.Ascending(l => l.TemplateHash).Descending(l => l.Timestamp),
                new CreateIndexOptions { Name = "ix_tplHash_ts" }),
            // default_language "none": không tách gốc từ kiểu tiếng Anh, hợp với log tiếng Việt.
            new CreateIndexModel<LogDocument>(
                keys.Text(l => l.Message).Text("ex.msg"),
                new CreateIndexOptions { Name = "tx_msg", DefaultLanguage = "none" }),
            new CreateIndexModel<LogDocument>(
                keys.Ascending(l => l.ExpireAt),
                new CreateIndexOptions { Name = "ttl_expireAt", ExpireAfter = TimeSpan.Zero }),
        ], ct);
    }
}
