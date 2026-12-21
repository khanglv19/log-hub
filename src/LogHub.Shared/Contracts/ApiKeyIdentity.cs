using LogHub.Shared.Logs;

namespace LogHub.Shared.Contracts;

/// <summary>Kết quả xác thực API key: key thuộc ứng dụng nào, môi trường nào, giữ log bao lâu.</summary>
public sealed record ApiKeyIdentity(string KeyId, string AppId, string AppSlug, string Env, RetentionPolicy Retention);

/// <summary>Số ngày giữ log theo mức độ. Verbose và Debug dùng chung DebugDays; Warning trở lên dùng WarningDays.</summary>
public sealed record RetentionPolicy(int DebugDays, int InformationDays, int WarningDays)
{
    public static RetentionPolicy Default { get; } = new(3, 30, 90);

    public int DaysFor(LogLevelNo level) => level switch
    {
        LogLevelNo.Verbose or LogLevelNo.Debug => DebugDays,
        LogLevelNo.Information => InformationDays,
        _ => WarningDays,
    };
}

/// <summary>
/// Hợp đồng giữa Ingestion và Management. Management sở hữu API key và cài đặt; Ingestion chỉ biết interface này,
/// nên hai module không tham chiếu nhau.
/// </summary>
public interface IApiKeyValidator
{
    ValueTask<ApiKeyIdentity?> ValidateAsync(string rawKey, CancellationToken cancellationToken);
}
