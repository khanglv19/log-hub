namespace LogHub.Alerting.Application;

public sealed record AlertRuleRequest(
    string Name,
    bool Enabled,
    string? App,
    string? Env,
    int MinLevel,
    string? Contains,
    int Threshold,
    int WindowMinutes,
    int CooldownMinutes,
    string? TelegramChatId);

public sealed record AlertRuleDto(
    string Id,
    string Name,
    bool Enabled,
    string? App,
    string? Env,
    int MinLevel,
    string? Contains,
    int Threshold,
    int WindowMinutes,
    int CooldownMinutes,
    string? TelegramChatId,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? LastFiredAt);

public sealed record AlertDto(
    string Id,
    string RuleId,
    string RuleName,
    DateTime FiredAt,
    string App,
    string Env,
    int MinLevel,
    int Count,
    int Threshold,
    int WindowMinutes,
    string SampleMessage,
    string SampleLogId,
    int SampleLevel,
    string Status,
    DateTime? AcknowledgedAt,
    string? AcknowledgedBy,
    string NotificationStatus,
    int NotificationAttempts,
    string? NotificationError);

public sealed record AlertPageDto(IReadOnlyList<AlertDto> Items, string? NextBefore, long OpenCount);

public sealed record TelegramStatusDto(bool Configured, string? BotUsername, string? Error);

public sealed record TelegramChatDto(string Id, string Title, string Type);

public sealed record TestResultDto(bool Ok, string? Error);
