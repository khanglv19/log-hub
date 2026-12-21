namespace LogHub.Alerting.Application;

public sealed class AlertingOptions
{
    public const string Section = "Alerting";

    /// <summary>Địa chỉ dashboard để chèn link vào tin nhắn (vd: http://localhost:3000). Trống thì không chèn link.</summary>
    public string? DashboardUrl { get; set; }

    /// <summary>Múi giờ hiển thị trong tin nhắn.</summary>
    public string TimeZone { get; set; } = "Asia/Ho_Chi_Minh";

    /// <summary>Số lần gửi tối đa cho một cảnh báo trước khi bỏ cuộc.</summary>
    public int MaxSendAttempts { get; set; } = 5;

    /// <summary>Chu kỳ quét các tin chưa gửi được để gửi lại.</summary>
    public TimeSpan RetrySweepInterval { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>Lịch sử cảnh báo giữ trong bao lâu.</summary>
    public int HistoryDays { get; set; } = 180;

    public TimeZoneInfo ResolveTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(TimeZone);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return TimeZoneInfo.CreateCustomTimeZone("UTC+7", TimeSpan.FromHours(7), "UTC+7", "UTC+7");
        }
    }
}

public sealed class TelegramOptions
{
    public const string Section = "Telegram";

    /// <summary>Token của bot lấy từ @BotFather. Bí mật: chỉ đặt qua biến môi trường Telegram__BotToken.</summary>
    public string? BotToken { get; set; }

    public string ApiBaseUrl { get; set; } = "https://api.telegram.org";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(BotToken);
}
