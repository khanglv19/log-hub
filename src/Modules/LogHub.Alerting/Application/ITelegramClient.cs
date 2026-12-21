namespace LogHub.Alerting.Application;

/// <summary>Gửi tin qua Telegram Bot API. Tách interface để test thay bằng bản giả.</summary>
public interface ITelegramClient
{
    bool IsConfigured { get; }

    Task<TestResultDto> SendMessageAsync(string chatId, string html, CancellationToken ct);

    Task<TelegramStatusDto> GetStatusAsync(CancellationToken ct);

    /// <summary>Các chat vừa nhắn cho bot (getUpdates), để người dùng chọn chat id mà không phải tự tra.</summary>
    Task<IReadOnlyList<TelegramChatDto>> GetRecentChatsAsync(CancellationToken ct);
}
