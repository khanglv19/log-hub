using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using LogHub.Shared.Logs;
using LogHub.Shared.Mongo;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LogHub.Query.Application;

public sealed class LiveTailRequest
{
    public string? App { get; set; }
    public string? Env { get; set; }
    public string? MinLevel { get; set; }

    /// <summary>Chỉ hiện log có message chứa chuỗi này (không phân biệt hoa thường).</summary>
    public string? Q { get; set; }
}

public sealed class LiveTailOptions
{
    public const string Section = "LiveTail";

    /// <summary>Số kết nối live tail cùng lúc tối đa trên một tiến trình (mỗi kết nối giữ một change stream).</summary>
    public int MaxConnections { get; set; } = 50;

    /// <summary>Không có log mới thì gửi "ping" sau khoảng này để proxy không cắt kết nối.</summary>
    public TimeSpan HeartbeatInterval { get; set; } = TimeSpan.FromSeconds(15);
}

/// <summary>
/// Live tail theo kiểu Event-Driven: mỗi trình duyệt mở một kết nối Server-Sent Events, phía sau là một MongoDB
/// Change Stream trên collection <c>logs</c> đã lọc sẵn ở server (chỉ insert, đúng app/env/mức độ).
/// Không phải hỏi lại CSDL liên tục, log mới xuất hiện ngay khi batch writer ghi xong.
/// </summary>
public sealed class LiveTailService(IMongoDatabase database, Microsoft.Extensions.Options.IOptions<LiveTailOptions> options)
{
    private readonly IMongoCollection<LogDocument> _logs = database.GetCollection<LogDocument>(CollectionNames.Logs);
    private readonly SemaphoreSlim _slots = new(options.Value.MaxConnections, options.Value.MaxConnections);
    private readonly TimeSpan _heartbeat = options.Value.HeartbeatInterval;

    public Dictionary<string, string[]>? Validate(LiveTailRequest r)
    {
        var errors = new Dictionary<string, string[]>();
        if (!string.IsNullOrWhiteSpace(r.MinLevel) && !LogLevelParser.TryParse(r.MinLevel, out _))
            errors["minLevel"] = ["Mức độ không hợp lệ."];
        if (r.Q is { Length: > 200 })
            errors["q"] = ["Chuỗi lọc tối đa 200 ký tự."];
        return errors.Count > 0 ? errors : null;
    }

    /// <summary>Giữ một chỗ; trả về null khi đã đủ số kết nối.</summary>
    public IDisposable? TryAcquire() => _slots.Wait(0) ? new Slot(_slots) : null;

    internal static BsonDocument BuildMatch(LiveTailRequest r)
    {
        var match = new BsonDocument("operationType", "insert");
        if (!string.IsNullOrWhiteSpace(r.App)) match["fullDocument.app"] = r.App.Trim();
        if (!string.IsNullOrWhiteSpace(r.Env)) match["fullDocument.env"] = r.Env.Trim();
        if (LogLevelParser.TryParse(r.MinLevel, out var level) && !string.IsNullOrWhiteSpace(r.MinLevel) && level > LogLevelNo.Verbose)
            match["fullDocument.lvl"] = new BsonDocument("$gte", (int)level);
        if (!string.IsNullOrWhiteSpace(r.Q))
            match["fullDocument.msg"] = new BsonRegularExpression(Regex.Escape(r.Q.Trim()), "i");
        return match;
    }

    public async IAsyncEnumerable<SseItem<object>> StreamAsync(LiveTailRequest r, [EnumeratorCancellation] CancellationToken ct)
    {
        var pipeline = new EmptyPipelineDefinition<ChangeStreamDocument<LogDocument>>()
            .Match(new BsonDocumentFilterDefinition<ChangeStreamDocument<LogDocument>>(BuildMatch(r)))
            // Bỏ props và stack trace cho nhẹ; bấm vào dòng log thì trang tải chi tiết riêng.
            .Project<ChangeStreamDocument<LogDocument>, ChangeStreamDocument<LogDocument>, ChangeStreamDocument<LogDocument>>(
                new BsonDocument { { "fullDocument.props", 0 }, { "fullDocument.ex.stack", 0 } });

        using var cursor = await _logs.WatchAsync(pipeline, new ChangeStreamOptions { MaxAwaitTime = _heartbeat, BatchSize = 500 }, ct);

        yield return new SseItem<object>(new { connectedAt = DateTime.UtcNow }, "ready");

        while (!ct.IsCancellationRequested)
        {
            bool hasNext;
            try
            {
                hasNext = await cursor.MoveNextAsync(ct);
            }
            catch (OperationCanceledException)
            {
                yield break;
            }
            if (!hasNext)
                yield break;

            var items = cursor.Current
                .Select(c => c.FullDocument)
                .Where(d => d is not null)
                .Select(d => new LogListItemDto(
                    d.Id.ToString(), d.Timestamp, d.App, d.Env, (int)d.Level, d.Level.ToString(),
                    d.Message, d.SourceContext, d.Exception?.Type, d.TraceId))
                .ToList();

            yield return items.Count > 0
                ? new SseItem<object>(items, "logs")
                : new SseItem<object>(new { at = DateTime.UtcNow }, "ping");
        }
    }

    private sealed class Slot(SemaphoreSlim slots) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
                slots.Release();
        }
    }
}
