using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace LogHub.Shared.Mongo;

public static class MongoSetup
{
    private static int _conventionsRegistered;

    public static IServiceCollection AddLogHubMongo(this IServiceCollection services)
    {
        RegisterConventions();

        services.AddSingleton<IMongoClient>(sp =>
        {
            var options = sp.GetRequiredService<IOptions<MongoOptions>>().Value;
            var settings = MongoClientSettings.FromConnectionString(options.ConnectionString);
            settings.ApplicationName = "LogHub";
            return new MongoClient(settings);
        });
        services.AddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<MongoOptions>>().Value;
            return sp.GetRequiredService<IMongoClient>().GetDatabase(options.Database);
        });
        services.AddHostedService<MongoSchemaInitializer>();
        return services;
    }

    private static void RegisterConventions()
    {
        if (Interlocked.Exchange(ref _conventionsRegistered, 1) == 1)
            return;

        ConventionRegistry.Register("loghub", new ConventionPack
        {
            new IgnoreExtraElementsConvention(true),
            new CamelCaseElementNameConvention(),
        }, _ => true);
        BsonSerializer.TryRegisterSerializer(new DateTimeSerializer(DateTimeKind.Utc));
    }
}

/// <summary>Tạo collection, index, TTL khi khởi động. Chạy xong mới nhận request (IHostedService.StartAsync chặn khởi động).</summary>
internal sealed class MongoSchemaInitializer(
    IMongoDatabase database,
    IEnumerable<IMongoSchemaSetup> setups,
    ILogger<MongoSchemaInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        foreach (var setup in setups)
        {
            await setup.EnsureAsync(database, cancellationToken);
        }
        logger.LogInformation("Đã kiểm tra schema MongoDB ({Count} module) trên database {Database}",
            setups.Count(), database.DatabaseNamespace.DatabaseName);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

public static class MongoDatabaseExtensions
{
    public static async Task<bool> CollectionExistsAsync(this IMongoDatabase database, string name, CancellationToken ct)
    {
        var filter = new BsonDocument("name", name);
        using var cursor = await database.ListCollectionNamesAsync(new ListCollectionNamesOptions { Filter = filter }, ct);
        return await cursor.AnyAsync(ct);
    }
}
