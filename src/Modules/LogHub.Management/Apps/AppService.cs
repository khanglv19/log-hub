using LogHub.Shared.Mongo;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LogHub.Management.Apps;

public enum AppError { None, NotFound, SlugTaken }

/// <summary>Nghiệp vụ quản lý ứng dụng và API key (lớp Application của module Management).</summary>
internal sealed class AppService(IMongoDatabase database, ApiKeyValidator validator, TimeProvider clock)
{
    private readonly IMongoCollection<ApplicationDocument> _apps = database.GetCollection<ApplicationDocument>(CollectionNames.Applications);
    private readonly IMongoCollection<ApiKeyDocument> _keys = database.GetCollection<ApiKeyDocument>(CollectionNames.ApiKeys);

    public async Task<IReadOnlyList<AppDto>> ListAsync(CancellationToken ct)
    {
        var apps = await _apps.Find(FilterDefinition<ApplicationDocument>.Empty).SortBy(a => a.Name).ToListAsync(ct);
        var keys = await _keys.Find(FilterDefinition<ApiKeyDocument>.Empty).ToListAsync(ct);
        var byApp = keys.ToLookup(k => k.AppId);
        return apps.Select(a => ToDto(a, byApp[a.Id])).ToList();
    }

    public async Task<AppDto?> GetAsync(string id, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out var oid))
            return null;
        var app = await _apps.Find(a => a.Id == oid).FirstOrDefaultAsync(ct);
        if (app is null)
            return null;
        var keys = await _keys.Find(k => k.AppId == oid).ToListAsync(ct);
        return ToDto(app, keys);
    }

    public async Task<(AppDto? App, AppError Error)> CreateAsync(CreateAppRequest request, CancellationToken ct)
    {
        var retention = request.Retention ?? new RetentionDto(3, 30, 90);
        var doc = new ApplicationDocument
        {
            Id = ObjectId.GenerateNewId(),
            Slug = request.Slug.Trim(),
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Retention = new RetentionSettings
            {
                DebugDays = retention.DebugDays,
                InformationDays = retention.InformationDays,
                WarningDays = retention.WarningDays,
            },
            IsActive = true,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };

        try
        {
            await _apps.InsertOneAsync(doc, cancellationToken: ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return (null, AppError.SlugTaken);
        }

        return (ToDto(doc, []), AppError.None);
    }

    public async Task<(AppDto? App, AppError Error)> UpdateAsync(string id, UpdateAppRequest request, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out var oid))
            return (null, AppError.NotFound);

        var update = Builders<ApplicationDocument>.Update
            .Set(a => a.Name, request.Name.Trim())
            .Set(a => a.Description, string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim())
            .Set(a => a.IsActive, request.IsActive)
            .Set(a => a.Retention, new RetentionSettings
            {
                DebugDays = request.Retention.DebugDays,
                InformationDays = request.Retention.InformationDays,
                WarningDays = request.Retention.WarningDays,
            });

        var result = await _apps.UpdateOneAsync(a => a.Id == oid, update, cancellationToken: ct);
        if (result.MatchedCount == 0)
            return (null, AppError.NotFound);

        await EvictKeysOfAppAsync(oid, ct);
        return (await GetAsync(id, ct), AppError.None);
    }

    public async Task<IReadOnlyList<ApiKeyDto>?> ListKeysAsync(string appId, CancellationToken ct)
    {
        if (!ObjectId.TryParse(appId, out var oid) || !await _apps.Find(a => a.Id == oid).AnyAsync(ct))
            return null;
        var keys = await _keys.Find(k => k.AppId == oid).SortByDescending(k => k.CreatedAt).ToListAsync(ct);
        return keys.Select(ToDto).ToList();
    }

    public async Task<CreatedApiKeyDto?> CreateKeyAsync(string appId, CreateApiKeyRequest request, CancellationToken ct)
    {
        if (!ObjectId.TryParse(appId, out var oid) || !await _apps.Find(a => a.Id == oid).AnyAsync(ct))
            return null;

        var raw = ApiKeyGenerator.Generate(request.Env);
        var doc = new ApiKeyDocument
        {
            Id = ObjectId.GenerateNewId(),
            AppId = oid,
            Env = request.Env.Trim(),
            Name = request.Name.Trim(),
            Prefix = ApiKeyGenerator.DisplayPrefix(raw),
            Hash = ApiKeyGenerator.Hash(raw),
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        await _keys.InsertOneAsync(doc, cancellationToken: ct);
        return new CreatedApiKeyDto(ToDto(doc), raw);
    }

    public async Task<bool> RevokeKeyAsync(string appId, string keyId, CancellationToken ct)
    {
        if (!ObjectId.TryParse(appId, out var aid) || !ObjectId.TryParse(keyId, out var kid))
            return false;

        var key = await _keys.FindOneAndUpdateAsync<ApiKeyDocument>(
            k => k.Id == kid && k.AppId == aid,
            Builders<ApiKeyDocument>.Update.Set(k => k.RevokedAt, clock.GetUtcNow().UtcDateTime),
            cancellationToken: ct);
        if (key is null)
            return false;

        validator.Evict(key.Hash);
        return true;
    }

    private async Task EvictKeysOfAppAsync(ObjectId appId, CancellationToken ct)
    {
        var hashes = await _keys.Find(k => k.AppId == appId).Project(k => k.Hash).ToListAsync(ct);
        foreach (var hash in hashes)
            validator.Evict(hash);
    }

    private static AppDto ToDto(ApplicationDocument a, IEnumerable<ApiKeyDocument> keys)
    {
        var list = keys.ToList();
        return new AppDto(
            a.Id.ToString(), a.Slug, a.Name, a.Description,
            new RetentionDto(a.Retention.DebugDays, a.Retention.InformationDays, a.Retention.WarningDays),
            a.IsActive, a.CreatedAt,
            list.Max(k => k.LastUsedAt),
            list.Count(k => k.RevokedAt is null));
    }

    private static ApiKeyDto ToDto(ApiKeyDocument k)
        => new(k.Id.ToString(), k.Name, k.Env, k.Prefix, k.CreatedAt, k.LastUsedAt, k.RevokedAt);
}
