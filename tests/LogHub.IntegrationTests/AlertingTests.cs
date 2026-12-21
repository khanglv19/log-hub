using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using LogHub.Alerting.Application;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace LogHub.IntegrationTests;

/// <summary>Telegram giả: ghi lại tin nhắn thay vì gửi thật.</summary>
public sealed class FakeTelegram : ITelegramClient
{
    public ConcurrentQueue<(string ChatId, string Html)> Sent { get; } = new();
    public bool Fail { get; set; }
    public bool IsConfigured => true;

    public Task<TestResultDto> SendMessageAsync(string chatId, string html, CancellationToken ct)
    {
        if (Fail) return Task.FromResult(new TestResultDto(false, "Telegram giả đang lỗi"));
        Sent.Enqueue((chatId, html));
        return Task.FromResult(new TestResultDto(true, null));
    }

    public Task<TelegramStatusDto> GetStatusAsync(CancellationToken ct) => Task.FromResult(new TelegramStatusDto(true, "fake_bot", null));

    public Task<IReadOnlyList<TelegramChatDto>> GetRecentChatsAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<TelegramChatDto>>([new TelegramChatDto("42", "Khang", "private")]);
}

[Collection(MongoCollection.Name)]
public sealed class AlertingTests(MongoFixture mongo) : IAsyncLifetime
{
    private readonly FakeTelegram _telegram = new();
    private LogHubFactory _factory = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        _factory = new LogHubFactory(mongo.Container.GetConnectionString(),
            services => services.AddSingleton<ITelegramClient>(_telegram));
        _admin = await _factory.CreateAdminClientAsync();
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private static async Task<T> EventuallyAsync<T>(Func<Task<T>> get, Func<T, bool> done, int seconds = 15)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (true)
        {
            var value = await get();
            if (done(value) || DateTime.UtcNow > until)
                return value;
            await Task.Delay(150);
        }
    }

    [Fact]
    public async Task Rule_fires_once_when_threshold_reached_then_stays_quiet_during_cooldown()
    {
        var (_, key) = await _admin.CreateAppWithKeyAsync("alert-app");
        var created = await _admin.PostAsJsonAsync("/api/v1/alert-rules", new
        {
            name = "Lỗi SQL", enabled = true, app = "alert-app", env = (string?)null, minLevel = 4, contains = "sql",
            threshold = 2, windowMinutes = 5, cooldownMinutes = 30, telegramChatId = "42",
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        await Task.Delay(2500); // Chờ bộ đánh giá nạp luật mới và mở change stream.

        await _factory.IngestAsync(key, new object[]
        {
            new { level = "Error", message = "Mất kết nối SQL lần 1" },
            new { level = "Warning", message = "SQL chậm" },          // dưới mức
            new { level = "Error", message = "Lỗi khác" },           // không chứa "sql"
        });
        await Task.Delay(1000);
        var page = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/alerts");
        Assert.Equal(0, page.GetProperty("items").GetArrayLength());

        await _factory.IngestAsync(key, new object[] { new { level = "Fatal", message = "Mất kết nối SQL lần 2" } });

        page = await EventuallyAsync(
            () => _admin.GetFromJsonAsync<JsonElement>("/api/v1/alerts"),
            p => p.GetProperty("items").GetArrayLength() == 1 && p.GetProperty("items")[0].GetProperty("notificationStatus").GetString() == "Sent");
        var alert = page.GetProperty("items")[0];
        Assert.Equal("Lỗi SQL", alert.GetProperty("ruleName").GetString());
        Assert.Equal(2, alert.GetProperty("count").GetInt32());
        Assert.Equal("Mất kết nối SQL lần 2", alert.GetProperty("sampleMessage").GetString());
        Assert.Equal("Sent", alert.GetProperty("notificationStatus").GetString());
        Assert.Equal(1, page.GetProperty("openCount").GetInt64());

        var (chat, html) = Assert.Single(_telegram.Sent);
        Assert.Equal("42", chat);
        Assert.Contains("Lỗi SQL", html);

        // Trong thời gian im lặng: thêm lỗi cũng không báo nữa.
        await _factory.IngestAsync(key, new object[]
        {
            new { level = "Error", message = "SQL 3" }, new { level = "Error", message = "SQL 4" }, new { level = "Error", message = "SQL 5" },
        });
        await _admin.SearchUntilAsync("app=alert-app&q=SQL&minLevel=Error", 5);
        await Task.Delay(1500);
        page = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/alerts");
        Assert.Equal(1, page.GetProperty("items").GetArrayLength());

        // Đánh dấu đã xử lý.
        var ack = await _admin.PostAsync($"/api/v1/alerts/{alert.GetProperty("id").GetString()}/ack", null);
        ack.EnsureSuccessStatusCode();
        var acked = await ack.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Acknowledged", acked.GetProperty("status").GetString());
        Assert.Equal("admin", acked.GetProperty("acknowledgedBy").GetString());
        var summary = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/alerts/summary");
        Assert.Equal(0, summary.GetProperty("open").GetInt64());
    }

    [Fact]
    public async Task Failed_send_is_recorded_for_retry()
    {
        _telegram.Fail = true;
        var (_, key) = await _admin.CreateAppWithKeyAsync("retry-app");
        (await _admin.PostAsJsonAsync("/api/v1/alert-rules", new
        {
            name = "Fatal", enabled = true, app = "retry-app", minLevel = 5, threshold = 1, windowMinutes = 1, cooldownMinutes = 0, telegramChatId = "42",
        })).EnsureSuccessStatusCode();
        await Task.Delay(2500);

        await _factory.IngestAsync(key, new object[] { new { level = "Fatal", message = "Sập" } });
        var page = await EventuallyAsync(
            () => _admin.GetFromJsonAsync<JsonElement>("/api/v1/alerts"),
            p => p.GetProperty("items").GetArrayLength() == 1 && p.GetProperty("items")[0].GetProperty("notificationStatus").GetString() == "Failed");
        var alert = page.GetProperty("items")[0];
        Assert.Equal("Failed", alert.GetProperty("notificationStatus").GetString());
        Assert.Equal("Telegram giả đang lỗi", alert.GetProperty("notificationError").GetString());
        Assert.Empty(_telegram.Sent);
    }

    [Fact]
    public async Task Rule_validation_and_viewer_permissions()
    {
        var bad = await _admin.PostAsJsonAsync("/api/v1/alert-rules", new { name = "", minLevel = 9, threshold = 0, windowMinutes = 0, cooldownMinutes = 0, telegramChatId = "abc" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var anonymous = await _factory.CreateClient().GetAsync("/api/v1/alert-rules");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var test = await _admin.PostAsJsonAsync("/api/v1/alert-rules/test", new { chatId = "42", ruleName = "Thử" });
        Assert.True((await test.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("ok").GetBoolean());
        var chats = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/alerting/telegram/chats");
        Assert.Equal("42", chats[0].GetProperty("id").GetString());
    }
}
