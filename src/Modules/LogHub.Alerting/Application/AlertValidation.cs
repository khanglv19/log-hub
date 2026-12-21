using System.Text.RegularExpressions;

namespace LogHub.Alerting.Application;

internal static partial class AlertValidation
{
    // Chat id Telegram: số (có thể âm với nhóm/kênh) hoặc @tên_kênh.
    [GeneratedRegex(@"^(-?\d{1,20}|@[A-Za-z][A-Za-z0-9_]{4,31})$")]
    private static partial Regex ChatIdRegex();

    public static Dictionary<string, string[]> Validate(AlertRuleRequest r)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(r.Name) || r.Name.Trim().Length > 80)
            errors["name"] = ["Tên luật bắt buộc, tối đa 80 ký tự."];
        if (r.App is { Length: > 40 })
            errors["app"] = ["Mã ứng dụng tối đa 40 ký tự."];
        if (r.Env is { Length: > 20 })
            errors["env"] = ["Môi trường tối đa 20 ký tự."];
        if (r.MinLevel is < 0 or > 5)
            errors["minLevel"] = ["Mức độ từ 0 (Verbose) đến 5 (Fatal)."];
        if (r.Contains is { Length: > 200 })
            errors["contains"] = ["Chuỗi lọc tối đa 200 ký tự."];
        if (r.Threshold is < 1 or > 100_000)
            errors["threshold"] = ["Ngưỡng từ 1 đến 100.000 log."];
        if (r.WindowMinutes is < 1 or > 1440)
            errors["windowMinutes"] = ["Khoảng thời gian từ 1 đến 1.440 phút (1 ngày)."];
        if (r.CooldownMinutes is < 0 or > 10_080)
            errors["cooldownMinutes"] = ["Thời gian im lặng từ 0 đến 10.080 phút (7 ngày)."];
        if (!string.IsNullOrWhiteSpace(r.TelegramChatId) && !ChatIdRegex().IsMatch(r.TelegramChatId.Trim()))
            errors["telegramChatId"] = ["Chat id là một số (vd: 123456789 hoặc -1001234567890) hoặc @ten_kenh."];
        return errors;
    }

    public static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
