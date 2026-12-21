using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LogHub.Management.Auth;

public sealed class UserDocument
{
    [BsonId]
    public ObjectId Id { get; set; }

    /// <summary>Luôn lưu chữ thường, có unique index.</summary>
    public string Username { get; set; } = "";

    public string DisplayName { get; set; } = "";

    /// <summary>PBKDF2 qua PasswordHasher của ASP.NET Core Identity.</summary>
    public string PasswordHash { get; set; } = "";

    public string Role { get; set; } = "";

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; }

    [BsonIgnoreIfNull]
    public DateTime? LastLoginAt { get; set; }
}

/// <summary>
/// Refresh token lưu dạng hash. Mỗi lần dùng sẽ bị thay bằng token mới (xoay vòng); nếu một token đã dùng
/// bị gửi lại (dấu hiệu bị đánh cắp) thì thu hồi toàn bộ phiên của người dùng đó.
/// </summary>
public sealed class RefreshTokenDocument
{
    [BsonId]
    public ObjectId Id { get; set; }

    public ObjectId UserId { get; set; }

    public string Hash { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    /// <summary>TTL index tự xóa token hết hạn.</summary>
    public DateTime ExpiresAt { get; set; }

    [BsonIgnoreIfNull]
    public DateTime? UsedAt { get; set; }
}
