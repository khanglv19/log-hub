using LogHub.Ingestion.Application;
using LogHub.Shared.Logs;
using LogHub.Shared.Mongo;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace LogHub.Ingestion.Infrastructure;

/// <summary>
/// Bộ ghi nền: gom log từ hàng đợi thành lô (tối đa BatchSize log hoặc mỗi FlushInterval) rồi InsertMany vào MongoDB.
/// Lỗi thì thử lại 3 lần; vẫn lỗi thì lưu lô ra file để lần khởi động sau tự nạp lại.
/// </summary>
internal sealed class LogBatchWriter(
    IngestionQueue queue,
    IngestionStats stats,
    IMongoDatabase database,
    IOptions<IngestionOptions> options,
    TimeProvider clock,
    ILogger<LogBatchWriter> logger) : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3)];

    private readonly IMongoCollection<LogDocument> _logs = database.GetCollection<LogDocument>(CollectionNames.Logs);
    private readonly IMongoCollection<LogMetricDocument> _metrics = database.GetCollection<LogMetricDocument>(CollectionNames.LogMetrics);
    private readonly IngestionOptions _options = options.Value;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        ReplayFailedBatches();
        await base.StartAsync(cancellationToken);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // Ngừng nhận log mới, đợi ghi nốt phần còn trong hàng đợi (trong giới hạn thời gian tắt của host).
        queue.Complete();
        if (ExecuteTask is not null)
            await Task.WhenAny(ExecuteTask, Task.Delay(Timeout.Infinite, cancellationToken));
        await base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var reader = queue.Reader;
        var batch = new List<LogDocument>(_options.BatchSize);

        // Không truyền stoppingToken vào vòng đọc: khi tắt, StopAsync đóng hàng đợi và vòng lặp tự kết thúc sau khi ghi hết.
        while (await reader.WaitToReadAsync(CancellationToken.None))
        {
            var deadline = clock.GetUtcNow() + _options.FlushInterval;
            while (batch.Count < _options.BatchSize)
            {
                while (batch.Count < _options.BatchSize && reader.TryRead(out var item))
                    batch.Add(item);
                if (batch.Count >= _options.BatchSize)
                    break;

                var remaining = deadline - clock.GetUtcNow();
                if (remaining <= TimeSpan.Zero)
                    break;

                using var wait = new CancellationTokenSource(remaining, clock);
                try
                {
                    if (!await reader.WaitToReadAsync(wait.Token))
                        break; // hàng đợi đã đóng
                }
                catch (OperationCanceledException)
                {
                    break; // hết thời gian gom lô
                }
            }

            if (batch.Count == 0)
                continue;
            queue.MarkDequeued(batch.Count);
            await WriteBatchAsync(batch);
            batch.Clear();
        }
    }

    private async Task WriteBatchAsync(List<LogDocument> batch)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await _logs.InsertManyAsync(batch, new InsertManyOptions { IsOrdered = false });
                break;
            }
            catch (MongoBulkWriteException<LogDocument> ex)
                when (ex.WriteErrors.All(e => e.Category == ServerErrorCategory.DuplicateKey) && ex.WriteConcernError is null)
            {
                // Id được tạo sẵn ở LogNormalizer, nên trùng khóa nghĩa là lần thử trước đã ghi được một phần: bỏ qua là đúng.
                break;
            }
            catch (Exception ex) when (attempt < RetryDelays.Length)
            {
                logger.LogWarning(ex, "Ghi {Count} log thất bại (lần {Attempt}), thử lại", batch.Count, attempt + 1);
                await Task.Delay(RetryDelays[attempt], clock);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ghi {Count} log thất bại sau {Attempts} lần, lưu ra file để nạp lại", batch.Count, attempt + 1);
                stats.AddFailed(batch.Count);
                SaveFailedBatch(batch);
                return;
            }
        }

        stats.AddWritten(batch.Count, clock.GetUtcNow().UtcDateTime);
        await WriteMetricsAsync(batch);
    }

    /// <summary>Ghi số đếm theo phút vào time-series log_metrics cho biểu đồ dashboard. Lỗi ở đây không làm mất log.</summary>
    private async Task WriteMetricsAsync(List<LogDocument> batch)
    {
        var points = batch
            .GroupBy(l => (Minute: TruncateToMinute(l.Timestamp), l.App, l.Env, Level: (int)l.Level))
            .Select(g => new LogMetricDocument
            {
                Minute = g.Key.Minute,
                Meta = new LogMetricMeta { App = g.Key.App, Env = g.Key.Env, Level = g.Key.Level },
                Count = g.Count(),
            })
            .ToList();

        try
        {
            await _metrics.InsertManyAsync(points, new InsertManyOptions { IsOrdered = false });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không ghi được {Count} điểm log_metrics", points.Count);
        }
    }

    private static DateTime TruncateToMinute(DateTime t) => new(t.Ticks - t.Ticks % TimeSpan.TicksPerMinute, DateTimeKind.Utc);

    private void SaveFailedBatch(List<LogDocument> batch)
    {
        try
        {
            Directory.CreateDirectory(_options.FailedBatchDirectory);
            var path = Path.Combine(_options.FailedBatchDirectory, $"{clock.GetUtcNow():yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.jsonl");
            using var writer = new StreamWriter(path);
            var settings = new JsonWriterSettings { OutputMode = JsonOutputMode.CanonicalExtendedJson };
            foreach (var doc in batch)
                writer.WriteLine(doc.ToBsonDocument().ToJson(settings));
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Không lưu được lô lỗi ra file: mất {Count} log", batch.Count);
        }
    }

    private void ReplayFailedBatches()
    {
        if (!Directory.Exists(_options.FailedBatchDirectory))
            return;

        foreach (var file in Directory.EnumerateFiles(_options.FailedBatchDirectory, "*.jsonl").Order())
        {
            try
            {
                var docs = File.ReadLines(file)
                    .Where(line => line.Length > 0)
                    .Select(line => BsonSerializer.Deserialize<LogDocument>(line))
                    .ToList();
                queue.EnqueueUnbounded(docs);
                File.Delete(file);
                logger.LogInformation("Nạp lại {Count} log từ {File}", docs.Count, Path.GetFileName(file));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Không nạp lại được {File}", file);
            }
        }
    }
}
