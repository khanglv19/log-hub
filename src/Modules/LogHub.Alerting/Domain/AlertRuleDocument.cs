using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LogHub.Alerting.Domain;

/// <summary>
/// Luật cảnh báo: "Có từ <see cref="Threshold"/> log mức ≥ <see cref="MinLevel"/> (khớp app/env/chữ) trong
/// <see cref="WindowMinutes"/> phút thì báo". Sau khi báo, im lặng <see cref="CooldownMinutes"/> phút để khỏi spam.
/// </summary>
public sealed class AlertRuleDocument
{
    [BsonId]
    public ObjectId Id { get; set; }

    public string Name { get; set; } = "";
    public bool Enabled { get; set; } = true;

    /// <summary>null = mọi ứng dụng.</summary>
    [BsonIgnoreIfNull]
    public string? App { get; set; }

    [BsonIgnoreIfNull]
    public string? Env { get; set; }

    public int MinLevel { get; set; } = 4;

    /// <summary>Chỉ đếm log có message chứa chuỗi này (không phân biệt hoa thường). null = mọi message.</summary>
    [BsonIgnoreIfNull]
    public string? Contains { get; set; }

    public int Threshold { get; set; } = 1;
    public int WindowMinutes { get; set; } = 5;
    public int CooldownMinutes { get; set; } = 30;

    /// <summary>Chat Telegram nhận cảnh báo (người, nhóm hoặc kênh). null = chỉ ghi lịch sử trên dashboard.</summary>
    [BsonIgnoreIfNull]
    public string? TelegramChatId { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    [BsonIgnoreIfNull]
    public DateTime? LastFiredAt { get; set; }
}
