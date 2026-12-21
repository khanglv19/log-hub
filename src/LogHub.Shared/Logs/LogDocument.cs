using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LogHub.Shared.Logs;

/// <summary>
/// Một dòng log trong collection <c>logs</c>. Ingestion ghi, Query đọc: đây là hợp đồng dữ liệu chung
/// nên nằm ở Shared. Tên trường ngắn để giảm dung lượng (MongoDB lưu tên trường trong từng tài liệu).
/// </summary>
public sealed class LogDocument
{
    [BsonId]
    public ObjectId Id { get; set; }

    /// <summary>Thời điểm sự kiện xảy ra (theo ứng dụng gửi).</summary>
    [BsonElement("ts")]
    public DateTime Timestamp { get; set; }

    /// <summary>Thời điểm LogHub nhận.</summary>
    [BsonElement("recvAt")]
    public DateTime ReceivedAt { get; set; }

    [BsonElement("app")]
    public string App { get; set; } = "";

    [BsonElement("env")]
    public string Env { get; set; } = "";

    [BsonElement("lvl")]
    [BsonRepresentation(BsonType.Int32)]
    public LogLevelNo Level { get; set; }

    [BsonElement("tpl")]
    [BsonIgnoreIfNull]
    public string? MessageTemplate { get; set; }

    /// <summary>Hash của template, dùng để gom các log cùng mẫu (top lỗi lặp lại).</summary>
    [BsonElement("tplHash")]
    public string TemplateHash { get; set; } = "";

    [BsonElement("msg")]
    public string Message { get; set; } = "";

    [BsonElement("ex")]
    [BsonIgnoreIfNull]
    public ExceptionInfo? Exception { get; set; }

    [BsonElement("src")]
    [BsonIgnoreIfNull]
    public string? SourceContext { get; set; }

    [BsonElement("host")]
    [BsonIgnoreIfNull]
    public string? Host { get; set; }

    [BsonElement("traceId")]
    [BsonIgnoreIfNull]
    public string? TraceId { get; set; }

    [BsonElement("spanId")]
    [BsonIgnoreIfNull]
    public string? SpanId { get; set; }

    [BsonElement("props")]
    [BsonIgnoreIfNull]
    public BsonDocument? Properties { get; set; }

    /// <summary>TTL index xóa tài liệu khi tới thời điểm này.</summary>
    [BsonElement("expireAt")]
    public DateTime ExpireAt { get; set; }
}

public sealed class ExceptionInfo
{
    [BsonElement("type")]
    [BsonIgnoreIfNull]
    public string? Type { get; set; }

    [BsonElement("msg")]
    [BsonIgnoreIfNull]
    public string? Message { get; set; }

    [BsonElement("stack")]
    public string Raw { get; set; } = "";
}
