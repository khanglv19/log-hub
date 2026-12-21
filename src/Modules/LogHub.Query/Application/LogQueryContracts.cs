namespace LogHub.Query.Application;

/// <summary>Bộ lọc tìm log. Mọi trường đều tùy chọn.</summary>
public sealed class LogSearchRequest
{
    public string? App { get; set; }
    public string? Env { get; set; }

    /// <summary>Mức độ tối thiểu (0 Verbose … 5 Fatal hoặc tên như "Warning").</summary>
    public string? MinLevel { get; set; }

    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    /// <summary>Tìm theo nội dung message và message của exception (text index).</summary>
    public string? Q { get; set; }

    public string? TraceId { get; set; }
    public string? Source { get; set; }
    public string? TemplateHash { get; set; }

    public int? Limit { get; set; }

    /// <summary>Con trỏ trả về từ trang trước (phân trang keyset).</summary>
    public string? Cursor { get; set; }
}

public sealed record LogListItemDto(
    string Id,
    DateTime Timestamp,
    string App,
    string Env,
    int Level,
    string LevelName,
    string Message,
    string? SourceContext,
    string? ExceptionType,
    string? TraceId);

public sealed record LogPageDto(IReadOnlyList<LogListItemDto> Items, string? NextCursor);

public sealed record ExceptionDto(string? Type, string? Message, string Raw);

public sealed record LogDetailDto(
    string Id,
    DateTime Timestamp,
    DateTime ReceivedAt,
    string App,
    string Env,
    int Level,
    string LevelName,
    string? MessageTemplate,
    string TemplateHash,
    string Message,
    ExceptionDto? Exception,
    string? SourceContext,
    string? Host,
    string? TraceId,
    string? SpanId,
    string? PropertiesJson,
    DateTime ExpireAt);
