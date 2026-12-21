using LogHub.Shared.Logs;
using LogHub.Shared.Mongo;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LogHub.Query.Application;

/// <summary>
/// Số liệu cho trang tổng quan. Biểu đồ đọc từ time-series <c>log_metrics</c> (đã đếm sẵn theo phút) nên rất nhẹ;
/// chỉ "lỗi lặp lại nhiều nhất" mới cần quét <c>logs</c>, và chỉ quét các dòng Error/Fatal trong khoảng thời gian.
/// </summary>
public sealed class StatsService(IMongoDatabase database, TimeProvider clock)
{
    public static readonly TimeSpan MaxRange = TimeSpan.FromDays(90);
    private const int LevelCount = 6;

    private readonly IMongoCollection<BsonDocument> _metrics = database.GetCollection<BsonDocument>(CollectionNames.LogMetrics);
    private readonly IMongoCollection<BsonDocument> _logs = database.GetCollection<BsonDocument>(CollectionNames.Logs);

    /// <summary>Chọn độ rộng cột sao cho biểu đồ có khoảng 50–150 cột.</summary>
    public static int PickBucketMinutes(TimeSpan range) => range.TotalHours switch
    {
        <= 2 => 1,
        <= 12 => 5,
        <= 48 => 30,
        <= 24 * 7 => 120,
        <= 24 * 31 => 360,
        _ => 1440,
    };

    public async Task<(StatsOverviewDto? Result, Dictionary<string, string[]>? Errors)> OverviewAsync(StatsRequest r, CancellationToken ct)
    {
        var to = (r.To ?? clock.GetUtcNow().UtcDateTime).ToUniversalTime();
        var from = (r.From ?? to.AddHours(-24)).ToUniversalTime();
        if (from >= to)
            return (null, new() { ["from"] = ["from phải trước to."] });
        if (to - from > MaxRange)
            return (null, new() { ["from"] = ["Khoảng thời gian tối đa 90 ngày."] });

        var bucket = PickBucketMinutes(to - from);
        var app = string.IsNullOrWhiteSpace(r.App) ? null : r.App.Trim();
        var env = string.IsNullOrWhiteSpace(r.Env) ? null : r.Env.Trim();

        var metricMatch = new BsonDocument("ts", new BsonDocument { { "$gte", from }, { "$lt", to } });
        if (app is not null) metricMatch["meta.app"] = app;
        if (env is not null) metricMatch["meta.env"] = env;

        var seriesTask = SeriesAsync(metricMatch, from, to, bucket, ct);
        var appsTask = AppsAsync(metricMatch, ct);
        var topTask = TopErrorsAsync(from, to, app, env, ct);
        await Task.WhenAll(seriesTask, appsTask, topTask);

        var series = seriesTask.Result;
        var totals = new long[LevelCount];
        foreach (var b in series)
            for (var i = 0; i < LevelCount; i++)
                totals[i] += b.Counts[i];

        return (new StatsOverviewDto(from, to, bucket, series, totals, appsTask.Result, topTask.Result), null);
    }

    private async Task<List<StatsBucketDto>> SeriesAsync(BsonDocument match, DateTime from, DateTime to, int bucket, CancellationToken ct)
    {
        var pipeline = new[]
        {
            new BsonDocument("$match", match),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", new BsonDocument
                    {
                        { "t", new BsonDocument("$dateTrunc", new BsonDocument { { "date", "$ts" }, { "unit", "minute" }, { "binSize", bucket } }) },
                        { "lvl", "$meta.lvl" },
                    }
                },
                { "count", new BsonDocument("$sum", "$count") },
            }),
        };
        var rows = await _metrics.Aggregate<BsonDocument>(pipeline, cancellationToken: ct).ToListAsync(ct);

        var byTime = new Dictionary<DateTime, int[]>();
        foreach (var row in rows)
        {
            var id = row["_id"].AsBsonDocument;
            var t = id["t"].ToUniversalTime();
            var lvl = id["lvl"].ToInt32();
            if (lvl is < 0 or >= LevelCount) continue;
            if (!byTime.TryGetValue(t, out var counts))
                byTime[t] = counts = new int[LevelCount];
            counts[lvl] += row["count"].ToInt32();
        }

        // Điền các cột trống bằng 0 để biểu đồ liền mạch. Mốc cột khớp với $dateTrunc (căn theo 2000-01-01).
        var step = TimeSpan.FromMinutes(bucket);
        var anchor = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var start = anchor + TimeSpan.FromTicks((from - anchor).Ticks / step.Ticks * step.Ticks);
        var result = new List<StatsBucketDto>();
        for (var t = start; t < to; t += step)
            result.Add(new StatsBucketDto(t, byTime.TryGetValue(t, out var c) ? c : new int[LevelCount]));
        return result;
    }

    private async Task<List<AppStatsDto>> AppsAsync(BsonDocument match, CancellationToken ct)
    {
        var pipeline = new[]
        {
            new BsonDocument("$match", match),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", "$meta.app" },
                { "total", new BsonDocument("$sum", "$count") },
                { "warnings", new BsonDocument("$sum", new BsonDocument("$cond", new BsonArray { new BsonDocument("$eq", new BsonArray { "$meta.lvl", 3 }), "$count", 0 })) },
                { "errors", new BsonDocument("$sum", new BsonDocument("$cond", new BsonArray { new BsonDocument("$gte", new BsonArray { "$meta.lvl", 4 }), "$count", 0 })) },
            }),
            new BsonDocument("$sort", new BsonDocument { { "errors", -1 }, { "total", -1 } }),
            new BsonDocument("$limit", 50),
        };
        var rows = await _metrics.Aggregate<BsonDocument>(pipeline, cancellationToken: ct).ToListAsync(ct);
        return rows.Select(r => new AppStatsDto(r["_id"].AsString, r["total"].ToInt64(), r["warnings"].ToInt64(), r["errors"].ToInt64())).ToList();
    }

    private async Task<List<TopErrorDto>> TopErrorsAsync(DateTime from, DateTime to, string? app, string? env, CancellationToken ct)
    {
        var match = new BsonDocument
        {
            { "ts", new BsonDocument { { "$gte", from }, { "$lt", to } } },
            { "lvl", new BsonDocument("$gte", (int)LogLevelNo.Error) },
        };
        if (app is not null) match["app"] = app;
        if (env is not null) match["env"] = env;

        var pipeline = new[]
        {
            new BsonDocument("$match", match),
            new BsonDocument("$sort", new BsonDocument("ts", -1)),
            new BsonDocument("$group", new BsonDocument
            {
                { "_id", "$tplHash" },
                { "count", new BsonDocument("$sum", 1) },
                { "last", new BsonDocument("$first", "$ts") },
                { "msg", new BsonDocument("$first", "$msg") },
                { "app", new BsonDocument("$first", "$app") },
                { "lvl", new BsonDocument("$max", "$lvl") },
            }),
            new BsonDocument("$sort", new BsonDocument { { "count", -1 }, { "last", -1 } }),
            new BsonDocument("$limit", 10),
        };
        var rows = await _logs.Aggregate<BsonDocument>(pipeline, new AggregateOptions { AllowDiskUse = true }, ct).ToListAsync(ct);
        return rows.Select(r =>
        {
            var lvl = r["lvl"].ToInt32();
            var msg = r["msg"].AsString;
            if (msg.Length > 300) msg = msg[..300] + "…";
            return new TopErrorDto(r["_id"].AsString, r["app"].AsString, lvl, ((LogLevelNo)lvl).ToString(), r["count"].ToInt64(), r["last"].ToUniversalTime(), msg);
        }).ToList();
    }
}
