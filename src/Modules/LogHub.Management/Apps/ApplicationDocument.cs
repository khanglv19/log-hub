using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LogHub.Management.Apps;

/// <summary>Một ứng dụng gửi log vào LogHub (vd: HardwareHub).</summary>
public sealed class ApplicationDocument
{
    [BsonId]
    public ObjectId Id { get; set; }

    /// <summary>Mã ngắn, duy nhất, dùng trong log và URL (vd: hardwarehub).</summary>
    public string Slug { get; set; } = "";

    public string Name { get; set; } = "";

    [BsonIgnoreIfNull]
    public string? Description { get; set; }

    public RetentionSettings Retention { get; set; } = new();

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }
}

public sealed class RetentionSettings
{
    public int DebugDays { get; set; } = 3;
    public int InformationDays { get; set; } = 30;
    public int WarningDays { get; set; } = 90;
}

/// <summary>API key lưu dạng hash; key gốc chỉ hiện một lần lúc tạo.</summary>
public sealed class ApiKeyDocument
{
    [BsonId]
    public ObjectId Id { get; set; }

    public ObjectId AppId { get; set; }

    public string Env { get; set; } = "";

    public string Name { get; set; } = "";

    /// <summary>Vài ký tự đầu để người dùng nhận ra key (vd: lh_live_AbC1).</summary>
    public string Prefix { get; set; } = "";

    /// <summary>SHA-256 dạng hex của key gốc.</summary>
    public string Hash { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    [BsonIgnoreIfNull]
    public DateTime? LastUsedAt { get; set; }

    [BsonIgnoreIfNull]
    public DateTime? RevokedAt { get; set; }
}
