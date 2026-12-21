using System.Net.Http.Json;
using System.Text.Json;

namespace LogHub.IntegrationTests;

[Collection(MongoCollection.Name)]
public sealed class DashboardTests(MongoFixture mongo) : IAsyncLifetime
{
    private LogHubFactory _factory = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        _factory = new LogHubFactory(mongo.Container.GetConnectionString());
        _admin = await _factory.CreateAdminClientAsync();
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Overview_counts_logs_by_level_app_and_repeated_error()
    {
        var (_, key) = await _admin.CreateAppWithKeyAsync("stats-app");
        var now = DateTime.UtcNow;
        await _factory.IngestAsync(key, new object[]
        {
            new { timestamp = now.AddMinutes(-30), level = "Information", message = "Bán hàng" },
            new { timestamp = now.AddMinutes(-20), level = "Warning", message = "Tồn kho thấp" },
            new { timestamp = now.AddMinutes(-10), level = "Error", messageTemplate = "Mất kết nối {Db}", message = "Mất kết nối A" },
            new { timestamp = now.AddMinutes(-5), level = "Error", messageTemplate = "Mất kết nối {Db}", message = "Mất kết nối B" },
            new { timestamp = now.AddMinutes(-4), level = "Fatal", message = "Sập" },
        });
        await _admin.SearchUntilAsync("app=stats-app", 5);

        JsonElement stats = default;
        for (var i = 0; i < 30; i++)
        {
            stats = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/stats/overview?app=stats-app&from={now.AddHours(-1):O}&to={now.AddMinutes(1):O}");
            if (stats.GetProperty("totals").EnumerateArray().Sum(t => t.GetInt64()) == 5) break;
            await Task.Delay(100);
        }

        Assert.Equal(1, stats.GetProperty("bucketMinutes").GetInt32());
        var totals = stats.GetProperty("totals").EnumerateArray().Select(t => t.GetInt64()).ToArray();
        Assert.Equal(new long[] { 0, 0, 1, 1, 2, 1 }, totals);
        Assert.Equal(5, stats.GetProperty("series").EnumerateArray().Sum(b => b.GetProperty("counts").EnumerateArray().Sum(c => c.GetInt32())));

        var app = stats.GetProperty("apps")[0];
        Assert.Equal("stats-app", app.GetProperty("app").GetString());
        Assert.Equal(1, app.GetProperty("warnings").GetInt64());
        Assert.Equal(3, app.GetProperty("errors").GetInt64());

        var top = stats.GetProperty("topErrors")[0];
        Assert.Equal(2, top.GetProperty("count").GetInt64());
        Assert.Equal("Mất kết nối B", top.GetProperty("message").GetString());
    }

    [Fact]
    public async Task Overview_rejects_bad_range()
    {
        var res = await _admin.GetAsync("/api/v1/stats/overview?from=2026-01-01T00:00:00Z&to=2025-01-01T00:00:00Z");
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Live_tail_streams_only_matching_new_logs()
    {
        var (_, key) = await _admin.CreateAppWithKeyAsync("live-app");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/logs/stream?app=live-app&minLevel=Warning");
        using var response = await _admin.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cts.Token);
        response.EnsureSuccessStatusCode();
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);

        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cts.Token));
        Assert.Equal("event: ready", await reader.ReadLineAsync(cts.Token));

        await _factory.IngestAsync(key, new object[]
        {
            new { level = "Information", message = "không hiện" },
            new { level = "Error", message = "Lỗi trực tiếp" },
        });

        string? data = null;
        while (await reader.ReadLineAsync(cts.Token) is { } line)
        {
            if (line == "event: logs")
            {
                data = (await reader.ReadLineAsync(cts.Token))![6..];
                break;
            }
        }

        var items = JsonDocument.Parse(data!).RootElement;
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal("Lỗi trực tiếp", items[0].GetProperty("message").GetString());
    }
}
