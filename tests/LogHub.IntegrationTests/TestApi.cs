using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace LogHub.IntegrationTests;

/// <summary>Các bước lặp lại trong test: tạo app + key, gửi log, chờ log được ghi xuống.</summary>
internal static class TestApi
{
    public static async Task<(string AppId, string Key)> CreateAppWithKeyAsync(this HttpClient admin, string slug, string env = "production")
    {
        var app = await admin.PostAsJsonAsync("/api/v1/apps", new { slug, name = slug });
        Assert.Equal(HttpStatusCode.Created, app.StatusCode);
        var appId = (await app.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;

        var key = await admin.PostAsJsonAsync($"/api/v1/apps/{appId}/keys", new { name = "test", env });
        key.EnsureSuccessStatusCode();
        var raw = (await key.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("rawKey").GetString()!;
        return (appId, raw);
    }

    public static async Task<HttpResponseMessage> IngestAsync(this LogHubFactory factory, string key, object events)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/logs") { Content = JsonContent.Create(events) };
        request.Headers.Add("X-Api-Key", key);
        var response = await factory.CreateClient().SendAsync(request);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return response;
    }

    public static async Task<JsonElement> SearchUntilAsync(this HttpClient admin, string query, int expected)
    {
        for (var i = 0; i < 50; i++)
        {
            var page = await admin.GetFromJsonAsync<JsonElement>("/api/v1/logs?" + query);
            if (page.GetProperty("items").GetArrayLength() >= expected)
                return page;
            await Task.Delay(100);
        }
        throw new TimeoutException($"Không thấy {expected} log cho truy vấn {query}");
    }
}
