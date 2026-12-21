using LogHub.Management.Apps;
using LogHub.Management.Auth;
using LogHub.Shared.Mongo;
using MongoDB.Driver;

namespace LogHub.Management.Infrastructure;

internal sealed class ManagementSchemaSetup : IMongoSchemaSetup
{
    public async Task EnsureAsync(IMongoDatabase database, CancellationToken ct)
    {
        var apps = database.GetCollection<ApplicationDocument>(CollectionNames.Applications);
        await apps.Indexes.CreateOneAsync(new CreateIndexModel<ApplicationDocument>(
            Builders<ApplicationDocument>.IndexKeys.Ascending(a => a.Slug),
            new CreateIndexOptions { Unique = true, Name = "ux_slug" }), cancellationToken: ct);

        var keys = database.GetCollection<ApiKeyDocument>(CollectionNames.ApiKeys);
        await keys.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<ApiKeyDocument>(Builders<ApiKeyDocument>.IndexKeys.Ascending(k => k.Hash),
                new CreateIndexOptions { Unique = true, Name = "ux_hash" }),
            new CreateIndexModel<ApiKeyDocument>(Builders<ApiKeyDocument>.IndexKeys.Ascending(k => k.AppId),
                new CreateIndexOptions { Name = "ix_app" }),
        ], ct);

        var users = database.GetCollection<UserDocument>(CollectionNames.Users);
        await users.Indexes.CreateOneAsync(new CreateIndexModel<UserDocument>(
            Builders<UserDocument>.IndexKeys.Ascending(u => u.Username),
            new CreateIndexOptions { Unique = true, Name = "ux_username" }), cancellationToken: ct);

        var refresh = database.GetCollection<RefreshTokenDocument>(CollectionNames.RefreshTokens);
        await refresh.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<RefreshTokenDocument>(Builders<RefreshTokenDocument>.IndexKeys.Ascending(t => t.Hash),
                new CreateIndexOptions { Unique = true, Name = "ux_hash" }),
            new CreateIndexModel<RefreshTokenDocument>(Builders<RefreshTokenDocument>.IndexKeys.Ascending(t => t.UserId),
                new CreateIndexOptions { Name = "ix_user" }),
            new CreateIndexModel<RefreshTokenDocument>(Builders<RefreshTokenDocument>.IndexKeys.Ascending(t => t.ExpiresAt),
                new CreateIndexOptions { Name = "ttl_expiresAt", ExpireAfter = TimeSpan.Zero }),
        ], ct);
    }
}
