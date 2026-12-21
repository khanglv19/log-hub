using System.Net;
using LogHub.Alerting.Domain;

namespace LogHub.Alerting.Application;

/// <summary>Soạn tin nhắn Telegram (parse_mode HTML). Mọi nội dung từ log đều được escape.</summary>
public static class AlertMessageFormatter
{
    private static readonly string[] LevelNames = ["Verbose", "Debug", "Information", "Warning", "Error", "Fatal"];

    public static string LevelName(int level) => level is >= 0 and < 6 ? LevelNames[level] : level.ToString();

    public static string Format(AlertDocument alert, string? dashboardUrl, TimeZoneInfo timeZone)
    {
        var icon = alert.SampleLevel >= 5 ? "🔥" : alert.SampleLevel >= 4 ? "🚨" : "⚠️";
        var sample = alert.SampleMessage.Length > 400 ? alert.SampleMessage[..400] + "…" : alert.SampleMessage;
        var lines = new List<string>
        {
            $"{icon} <b>{H(alert.RuleName)}</b>",
            alert.Threshold <= 1
                ? $"Có log mức {H(LevelName(alert.SampleLevel))}."
                : $"{alert.Count} log mức {H(LevelName(alert.MinLevel))} trở lên trong {alert.WindowMinutes} phút (ngưỡng {alert.Threshold}).",
            $"Ứng dụng: <b>{H(alert.App)}</b> / {H(alert.Env)}",
            $"Thời điểm: {TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(alert.FiredAt, DateTimeKind.Utc), timeZone):dd/MM/yyyy HH:mm:ss}",
            "",
            $"<code>{H(sample)}</code>",
        };

        if (!string.IsNullOrWhiteSpace(dashboardUrl))
        {
            var url = $"{dashboardUrl.TrimEnd('/')}/alerts?id={alert.Id}";
            lines.Add("");
            lines.Add($"<a href=\"{H(url)}\">Mở LogHub</a>");
        }
        return string.Join('\n', lines);
    }

    private static string H(string value) => WebUtility.HtmlEncode(value);
}
