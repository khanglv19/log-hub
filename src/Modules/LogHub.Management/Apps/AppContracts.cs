namespace LogHub.Management.Apps;

public sealed record RetentionDto(int DebugDays, int InformationDays, int WarningDays);

public sealed record AppDto(
    string Id,
    string Slug,
    string Name,
    string? Description,
    RetentionDto Retention,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? LastLogAt,
    int ActiveKeyCount);

public sealed record CreateAppRequest(string Slug, string Name, string? Description, RetentionDto? Retention);

public sealed record UpdateAppRequest(string Name, string? Description, RetentionDto Retention, bool IsActive);

public sealed record ApiKeyDto(
    string Id,
    string Name,
    string Env,
    string Prefix,
    DateTime CreatedAt,
    DateTime? LastUsedAt,
    DateTime? RevokedAt);

public sealed record CreateApiKeyRequest(string Name, string Env);

/// <summary>Trả về key gốc đúng một lần, ngay lúc tạo.</summary>
public sealed record CreatedApiKeyDto(ApiKeyDto Key, string RawKey);
