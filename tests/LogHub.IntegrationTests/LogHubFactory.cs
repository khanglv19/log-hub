using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using Testcontainers.MongoDb;

namespace LogHub.IntegrationTests;

/// <summary>
/// Dựng MongoDB thật (replica set một node, giống môi trường chạy) bằng Testcontainers và chạy LogHub.Api trong bộ nhớ.
/// Mỗi lớp test dùng một database riêng.
/// </summary>
public sealed class MongoFixture : IAsyncLifetime
{
    public MongoDbContainer Container { get; } = new MongoDbBuilder("mongo:9.0")
        .WithReplicaSet("rs0")
        .Build();

    public Task InitializeAsync() => Container.StartAsync();

    public Task DisposeAsync() => Container.DisposeAsync().AsTask();
}

[CollectionDefinition(Name)]
public sealed class MongoCollection : ICollectionFixture<MongoFixture>
{
    public const string Name = "mongo";
}

public sealed class LogHubFactory(string connectionString, Action<IServiceCollection>? configureServices = null) : WebApplicationFactory<Program>
{
    public const string AdminPassword = "Test@Admin123";
    public string Database { get; } = "loghub_test_" + Guid.NewGuid().ToString("N")[..8];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Mongo:ConnectionString", connectionString);
        builder.UseSetting("Mongo:Database", Database);
        builder.UseSetting("Jwt:SigningKey", "test-signing-key-that-is-long-enough-1234567890");
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Ingestion:FlushInterval", "00:00:00.100");
        builder.UseSetting("Ingestion:MaxEventsPerRequest", "50");
        builder.UseSetting("Ingestion:FailedBatchDirectory", Path.Combine(Path.GetTempPath(), "loghub-failed-" + Database));
        builder.UseSetting("Serilog:MinimumLevel:Default", "Warning");
        builder.UseSetting("Alerting:RetrySweepInterval", "00:00:00.500");
        if (configureServices is not null)
            builder.ConfigureTestServices(configureServices);
    }

    public IMongoDatabase MongoDatabase => Services.GetRequiredService<IMongoDatabase>();

    public async Task<HttpClient> CreateAdminClientAsync()
    {
        var client = CreateClient();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = "admin", password = AdminPassword });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<LoginBody>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        return client;
    }

    public sealed record LoginBody(string AccessToken, string RefreshToken);
}
