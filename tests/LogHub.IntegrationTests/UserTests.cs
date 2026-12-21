using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace LogHub.IntegrationTests;

[Collection(MongoCollection.Name)]
public sealed class UserTests(MongoFixture mongo) : IAsyncLifetime
{
    private LogHubFactory _factory = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        _factory = new LogHubFactory(mongo.Container.GetConnectionString());
        _admin = await _factory.CreateAdminClientAsync();
    }

    public async Task DisposeAsync() => await _factory.DisposeAsync();

    private async Task<(HttpResponseMessage Response, JsonElement Body)> LoginAsync(string username, string password)
    {
        var res = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/login", new { username, password });
        return (res, res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<JsonElement>() : default);
    }

    private HttpClient ClientWith(string accessToken)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    [Fact]
    public async Task Admin_creates_viewer_who_can_read_but_not_manage()
    {
        var created = await _admin.PostAsJsonAsync("/api/v1/users", new { username = "Lan.Nguyen", displayName = "Lan", role = "Viewer", password = "Lan@12345" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        var dup = await _admin.PostAsJsonAsync("/api/v1/users", new { username = "lan.nguyen", displayName = "Lan 2", role = "Viewer", password = "Lan@12345" });
        Assert.Equal(HttpStatusCode.BadRequest, dup.StatusCode);

        var (login, body) = await LoginAsync("lan.nguyen", "Lan@12345");
        login.EnsureSuccessStatusCode();
        var viewer = ClientWith(body.GetProperty("accessToken").GetString()!);

        Assert.Equal(HttpStatusCode.OK, (await viewer.GetAsync("/api/v1/logs")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.GetAsync("/api/v1/users")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await viewer.PostAsJsonAsync("/api/v1/apps", new { slug = "x-app", name = "x" })).StatusCode);
    }

    [Fact]
    public async Task Locking_a_user_blocks_login_and_refresh_and_admin_cannot_lock_self()
    {
        var created = await (await _admin.PostAsJsonAsync("/api/v1/users", new { username = "minh", displayName = "Minh", role = "Viewer", password = "Minh@12345" }))
            .Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetString();
        var (_, session) = await LoginAsync("minh", "Minh@12345");

        (await _admin.PutAsJsonAsync($"/api/v1/users/{id}", new { displayName = "Minh", role = "Viewer", isActive = false })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync("minh", "Minh@12345")).Response.StatusCode);
        var refresh = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = session.GetProperty("refreshToken").GetString() });
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);

        var me = await _admin.GetFromJsonAsync<JsonElement>("/api/v1/auth/me");
        var self = await _admin.PutAsJsonAsync($"/api/v1/users/{me.GetProperty("id").GetString()}", new { displayName = "Admin", role = "Viewer", isActive = true });
        Assert.Equal(HttpStatusCode.Conflict, self.StatusCode);
    }

    [Fact]
    public async Task Changing_password_requires_current_one_and_returns_fresh_session()
    {
        await _admin.PostAsJsonAsync("/api/v1/users", new { username = "hoa", displayName = "Hoa", role = "Admin", password = "Hoa@12345" });
        var (_, session) = await LoginAsync("hoa", "Hoa@12345");
        var client = ClientWith(session.GetProperty("accessToken").GetString()!);

        var wrong = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = "sai", newPassword = "Hoa@67890" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);

        var ok = await client.PostAsJsonAsync("/api/v1/auth/change-password", new { currentPassword = "Hoa@12345", newPassword = "Hoa@67890" });
        ok.EnsureSuccessStatusCode();
        Assert.False(string.IsNullOrEmpty((await ok.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("refreshToken").GetString()));

        // Refresh token cũ đã bị thu hồi, mật khẩu cũ không dùng được nữa.
        var oldRefresh = await _factory.CreateClient().PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = session.GetProperty("refreshToken").GetString() });
        Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync("hoa", "Hoa@12345")).Response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync("hoa", "Hoa@67890")).Response.StatusCode);
    }
}
