using System.Net.Http.Json;
using System.Text.Json;
using LogHub.Alerting.Application;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LogHub.Alerting.Infrastructure;

/// <summary>
/// Gọi Telegram Bot API. Token nằm trong URL nên HttpClient này đã tắt log mặc định (xem AlertingModule),
/// và mọi thông báo lỗi trả ra đều không chứa URL.
/// </summary>
internal sealed class TelegramClient(IHttpClientFactory httpFactory, IOptions<TelegramOptions> options, ILogger<TelegramClient> logger) : ITelegramClient
{
    public const string HttpClientName = "telegram";

    private readonly TelegramOptions _options = options.Value;

    public bool IsConfigured => _options.IsConfigured;

    private HttpClient Http => httpFactory.CreateClient(HttpClientName);

    private string Url(string method) => $"{_options.ApiBaseUrl.TrimEnd('/')}/bot{_options.BotToken}/{method}";

    public async Task<TestResultDto> SendMessageAsync(string chatId, string html, CancellationToken ct)
    {
        if (!IsConfigured)
            return new TestResultDto(false, "Server chưa cấu hình bot Telegram (biến môi trường Telegram__BotToken).");

        try
        {
            using var response = await Http.PostAsJsonAsync(Url("sendMessage"), new
            {
                chat_id = chatId,
                text = html,
                parse_mode = "HTML",
                link_preview_options = new { is_disabled = true },
            }, ct);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            if (body.TryGetProperty("ok", out var ok) && ok.GetBoolean())
                return new TestResultDto(true, null);

            var description = body.TryGetProperty("description", out var d) ? d.GetString() : null;
            return new TestResultDto(false, $"Telegram trả lỗi {(int)response.StatusCode}: {description ?? "không rõ"}");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            if (ct.IsCancellationRequested) throw;
            logger.LogWarning("Không gọi được Telegram: {Error}", ex.GetType().Name);
            return new TestResultDto(false, $"Không kết nối được Telegram ({ex.GetType().Name}).");
        }
    }

    public async Task<TelegramStatusDto> GetStatusAsync(CancellationToken ct)
    {
        if (!IsConfigured)
            return new TelegramStatusDto(false, null, null);
        try
        {
            var body = await Http.GetFromJsonAsync<JsonElement>(Url("getMe"), ct);
            return body.GetProperty("ok").GetBoolean()
                ? new TelegramStatusDto(true, body.GetProperty("result").GetProperty("username").GetString(), null)
                : new TelegramStatusDto(true, null, "Token bot không hợp lệ.");
        }
        catch (HttpRequestException ex)
        {
            return new TelegramStatusDto(true, null, ex.StatusCode == System.Net.HttpStatusCode.Unauthorized
                ? "Token bot không hợp lệ."
                : "Không kết nối được Telegram.");
        }
    }

    public async Task<IReadOnlyList<TelegramChatDto>> GetRecentChatsAsync(CancellationToken ct)
    {
        if (!IsConfigured)
            return [];
        var body = await Http.GetFromJsonAsync<JsonElement>(Url("getUpdates") + "?limit=100&allowed_updates=%5B%22message%22%2C%22channel_post%22%2C%22my_chat_member%22%5D", ct);
        var chats = new Dictionary<string, TelegramChatDto>();
        if (!body.TryGetProperty("result", out var updates))
            return [];

        foreach (var update in updates.EnumerateArray())
        {
            foreach (var kind in new[] { "message", "channel_post", "my_chat_member" })
            {
                if (!update.TryGetProperty(kind, out var item) || !item.TryGetProperty("chat", out var chat))
                    continue;
                var id = chat.GetProperty("id").GetRawText();
                var type = chat.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "";
                var title = chat.TryGetProperty("title", out var ti) ? ti.GetString()
                    : string.Join(' ', new[] { "first_name", "last_name" }
                        .Select(p => chat.TryGetProperty(p, out var v) ? v.GetString() : null)
                        .Where(v => !string.IsNullOrEmpty(v)));
                chats[id] = new TelegramChatDto(id, string.IsNullOrWhiteSpace(title) ? id : title!, type);
            }
        }
        return chats.Values.ToList();
    }
}
