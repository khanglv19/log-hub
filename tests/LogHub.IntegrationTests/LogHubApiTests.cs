using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using LogHub.Shared.Mongo;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LogHub.IntegrationTests;

[Collection(MongoCollection.Name)]
public sealed class LogHubApiTests(MongoFixture mongo) : IAsyncLifetime
{
    private LogHubFactory _factory = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        _factory = new LogHubFactory(mongo.Container.GetConnectionString());
        _admin = await _factory.CreateAdminClientAsync();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
    }

    private async Task<(string AppId, string Key)> CreateAppWithKeyAsync(string slug, string env = "production")
    {
        var app = await _admin.PostAsJsonAsync("/api/v1/apps", new { slug, name = slug });
        Assert.Equal(HttpStatusCode.Created, app.StatusCode);
        var appId = (await app.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;

        var key = await _admin.PostAsJsonAsync($"/api/v1/apps/{appId}/keys", new { name = "test", env });
        key.EnsureSuccessStatusCode();
        var raw = (await key.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rawKey").GetString()!;
        return (appId, raw);
    }

    private async Task<HttpResponseMessage> IngestAsync(string key, object events)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/logs") { Content = JsonContent.Create(events) };
        request.Headers.Add("X-Api-Key", key);
        return await _factory.CreateClient().SendAsync(request);
    }

    private async Task<JsonElement> SearchUntilAsync(string query, int expected)
    {
        for (var i = 0; i < 50; i++)
        {
            var page = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/logs?" + query);
            if (page.GetProperty("items").GetArrayLength() >= expected)
                return page;
            await Task.Delay(100);
        }
        throw new TimeoutException($"Không thấy {expected} log cho truy vấn {query}");
    }

    [Fact]
    public async Task Logs_sent_with_an_api_key_can_be_searched_and_read()
    {
        var (_, key) = await CreateAppWithKeyAsync("shop");
        var response = await IngestAsync(key, new object[]
        {
            new { level = "Error", messageTemplate = "Không lưu được hóa đơn {InvoiceNo}", message = "Không lưu được hóa đơn HD000123",
                  exception = "System.InvalidOperationException: Hết hàng\n   at Shop.Sell()", traceId = "trace-1",
                  properties = new Dictionary<string, object> { ["InvoiceNo"] = "HD000123", ["SourceContext"] = "Shop.Sales" } },
            new { level = "Information", message = "Đăng nhập thành công", traceId = "trace-1" },
            new { level = "nope", message = "bị từ chối" },
        });

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, result.GetProperty("accepted").GetInt32());
        Assert.Equal(1, result.GetProperty("rejected").GetInt32());
        Assert.Equal(2, result.GetProperty("errors")[0].GetProperty("index").GetInt32());

        var all = await SearchUntilAsync("app=shop", 2);
        Assert.Equal(2, all.GetProperty("items").GetArrayLength());

        var errors = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/logs?app=shop&minLevel=Warning");
        var error = Assert.Single(errors.GetProperty("items").EnumerateArray());
        Assert.Equal("Shop.Sales", error.GetProperty("sourceContext").GetString());
        Assert.Equal("System.InvalidOperationException", error.GetProperty("exceptionType").GetString());

        var text = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/logs?app=shop&q=" + Uri.EscapeDataString("hóa đơn"));
        Assert.Single(text.GetProperty("items").EnumerateArray());

        var trace = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/logs?traceId=trace-1");
        Assert.Equal(2, trace.GetProperty("items").GetArrayLength());

        var detail = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/logs/{error.GetProperty("id").GetString()}");
        Assert.Equal("Hết hàng", detail.GetProperty("exception").GetProperty("message").GetString());
        Assert.Contains("HD000123", detail.GetProperty("propertiesJson").GetString());
        Assert.Equal("production", detail.GetProperty("env").GetString());
    }

    [Fact]
    public async Task Keyset_pagination_walks_every_log_once()
    {
        var (_, key) = await CreateAppWithKeyAsync("pager");
        var start = DateTimeOffset.UtcNow.AddMinutes(-10);
        var events = Enumerable.Range(0, 7).Select(i => new { message = $"log {i}", timestamp = start.AddSeconds(i % 3) }).ToArray();
        (await IngestAsync(key, events)).EnsureSuccessStatusCode();
        await SearchUntilAsync("app=pager", 7);

        var seen = new List<string>();
        string? cursor = null;
        do
        {
            var url = "/api/v1/logs?app=pager&limit=3" + (cursor is null ? "" : "&cursor=" + cursor);
            var page = await _admin.GetFromJsonAsync<JsonElement>(url);
            seen.AddRange(page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("message").GetString()!));
            cursor = page.GetProperty("nextCursor").GetString();
        } while (cursor is not null);

        Assert.Equal(7, seen.Count);
        Assert.Equal(7, seen.Distinct().Count());
    }

    [Fact]
    public async Task Revoked_or_unknown_keys_are_refused()
    {
        var (appId, key) = await CreateAppWithKeyAsync("revoke");
        (await IngestAsync(key, new[] { new { message = "ok" } })).EnsureSuccessStatusCode();

        var keys = await _admin.GetFromJsonAsync<JsonElement>($"/api/v1/apps/{appId}/keys");
        var keyId = keys[0].GetProperty("id").GetString();
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"/api/v1/apps/{appId}/keys/{keyId}")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await IngestAsync(key, new[] { new { message = "x" } })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await IngestAsync("lh_live_" + new string('A', 32), new[] { new { message = "x" } })).StatusCode);
    }

    [Fact]
    public async Task Bad_requests_are_rejected()
    {
        var (_, key) = await CreateAppWithKeyAsync("bad");

        var tooMany = Enumerable.Range(0, 51).Select(i => new { message = "x" }).ToArray();
        Assert.Equal(HttpStatusCode.BadRequest, (await IngestAsync(key, tooMany)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await IngestAsync(key, Array.Empty<object>())).StatusCode);

        var malformed = new HttpRequestMessage(HttpMethod.Post, "/api/v1/logs")
        {
            Content = new StringContent("{not json", Encoding.UTF8, "application/json"),
        };
        malformed.Headers.Add("X-Api-Key", key);
        Assert.Equal(HttpStatusCode.BadRequest, (await _factory.CreateClient().SendAsync(malformed)).StatusCode);
    }

    [Fact]
    public async Task Dashboard_endpoints_require_login_and_admin_rights()
    {
        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/logs")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/apps")).StatusCode);

        var wrong = await anonymous.PostAsJsonAsync("/api/v1/auth/login", new { username = "admin", password = "sai" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);

        var duplicate = await _admin.PostAsJsonAsync("/api/v1/apps", new { slug = "dupe", name = "A" });
        duplicate.EnsureSuccessStatusCode();
        var again = await _admin.PostAsJsonAsync("/api/v1/apps", new { slug = "dupe", name = "B" });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [Fact]
    public async Task Refresh_tokens_rotate_and_reuse_revokes_the_session()
    {
        var client = _factory.CreateClient();
        var login = await (await client.PostAsJsonAsync("/api/v1/auth/login",
            new { username = "admin", password = LogHubFactory.AdminPassword })).Content.ReadFromJsonAsync<JsonElement>();
        var first = login.GetProperty("refreshToken").GetString();

        var refreshed = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = first });
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var second = (await refreshed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("refreshToken").GetString();
        Assert.NotEqual(first, second);

        // Dùng lại token cũ = dấu hiệu bị đánh cắp: bị từ chối và token mới cũng mất hiệu lực.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = first })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = second })).StatusCode);
    }

    [Fact]
    public async Task Schema_has_ttl_text_index_and_time_series_metrics()
    {
        var db = _factory.MongoDatabase;
        var indexes = await (await db.GetCollection<BsonDocument>(CollectionNames.Logs).Indexes.ListAsync()).ToListAsync();
        var ttl = indexes.Single(i => i["name"] == "ttl_expireAt");
        Assert.Equal(0, ttl["expireAfterSeconds"].ToInt32());
        Assert.Contains(indexes, i => i["name"] == "tx_msg");

        var collections = await (await db.ListCollectionsAsync(new ListCollectionsOptions
        {
            Filter = new BsonDocument("name", CollectionNames.LogMetrics),
        })).ToListAsync();
        Assert.Equal("timeseries", Assert.Single(collections)["type"].AsString);
    }

    [Fact]
    public async Task Written_logs_are_counted_in_log_metrics()
    {
        var (_, key) = await CreateAppWithKeyAsync("metrics");
        (await IngestAsync(key, new[] { new { level = "Error", message = "a" }, new { level = "Error", message = "b" } })).EnsureSuccessStatusCode();
        await SearchUntilAsync("app=metrics", 2);

        var metrics = _factory.MongoDatabase.GetCollection<BsonDocument>(CollectionNames.LogMetrics);
        var total = 0;
        for (var i = 0; i < 30 && total < 2; i++)
        {
            var docs = await metrics.Find(new BsonDocument("meta.app", "metrics")).ToListAsync();
            total = docs.Sum(d => d["count"].ToInt32());
            if (total < 2) await Task.Delay(100);
        }
        Assert.Equal(2, total);
    }
}
