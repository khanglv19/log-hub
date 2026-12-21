using System.Text.Json;

namespace LogHub.Ingestion.Application;

/// <summary>Một log do ứng dụng gửi lên. Chỉ cần message (hoặc messageTemplate); các trường khác tùy chọn.</summary>
public sealed class IngestEvent
{
    public DateTimeOffset? Timestamp { get; set; }
    public string? Level { get; set; }
    public string? MessageTemplate { get; set; }
    public string? Message { get; set; }
    public string? Exception { get; set; }
    public Dictionary<string, JsonElement>? Properties { get; set; }
    public string? TraceId { get; set; }
    public string? SpanId { get; set; }
}

public sealed record IngestError(int Index, string Error);

public sealed record IngestResponse(int Accepted, int Rejected, IReadOnlyList<IngestError> Errors);
