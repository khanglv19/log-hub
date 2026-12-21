using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LogHub.Alerting.Domain;

public enum AlertStatus
{
    Open = 0,
    Acknowledged = 1,
}

public enum NotificationStatus
{
    /// <summary>Chờ gửi.</summary>
    Pending = 0,
    /// <summary>Một tiến trình đã nhận việc gửi (tránh gửi trùng).</summary>
    Sending = 1,
    Sent = 2,
    /// <summary>Gửi lỗi; còn lượt thì sẽ thử lại vào <see cref="NotificationInfo.NextAttemptAt"/>.</summary>
    Failed = 3,
    /// <summary>Luật không có chat Telegram, hoặc server chưa cấu hình bot.</summary>
    Skipped = 4,
}

/// <summary>Một lần cảnh báo được kích hoạt. Được ghi vào collection <c>alerts</c>; bộ gửi Telegram lắng nghe collection này.</summary>
public sealed class AlertDocument
{
    [BsonId]
    public ObjectId Id { get; set; }

    public ObjectId RuleId { get; set; }
    public string RuleName { get; set; } = "";
    public DateTime FiredAt { get; set; }

    public string App { get; set; } = "";
    public string Env { get; set; } = "";
    public int MinLevel { get; set; }

    /// <summary>Số log khớp trong cửa sổ lúc kích hoạt.</summary>
    public int Count { get; set; }
    public int Threshold { get; set; }
    public int WindowMinutes { get; set; }

    public string SampleMessage { get; set; } = "";
    public string SampleLogId { get; set; } = "";
    public int SampleLevel { get; set; }

    [BsonRepresentation(BsonType.Int32)]
    public AlertStatus Status { get; set; }

    [BsonIgnoreIfNull]
    public DateTime? AcknowledgedAt { get; set; }

    [BsonIgnoreIfNull]
    public string? AcknowledgedBy { get; set; }

    [BsonIgnoreIfNull]
    public string? TelegramChatId { get; set; }

    public NotificationInfo Notification { get; set; } = new();

    /// <summary>Lịch sử cảnh báo tự xóa sau 180 ngày.</summary>
    public DateTime ExpireAt { get; set; }
}

public sealed class NotificationInfo
{
    [BsonRepresentation(BsonType.Int32)]
    public NotificationStatus Status { get; set; }

    public int Attempts { get; set; }

    [BsonIgnoreIfNull]
    public DateTime? NextAttemptAt { get; set; }

    [BsonIgnoreIfNull]
    public DateTime? ClaimedAt { get; set; }

    [BsonIgnoreIfNull]
    public DateTime? SentAt { get; set; }

    [BsonIgnoreIfNull]
    public string? LastError { get; set; }
}
