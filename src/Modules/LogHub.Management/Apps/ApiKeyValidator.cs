using LogHub.Shared.Contracts;
using LogHub.Shared.Mongo;
using Microsoft.Extensions.Caching.Memory;
using MongoDB.Driver;

namespace LogHub.Management.Apps;

/// <summary>
/// Kiểm tra API key cho module Ingestion. Kết quả (kể cả "không hợp lệ") được cache 5 phút
/// để mỗi request nhận log không phải đọc MongoDB; vì vậy thu hồi key có hiệu lực trong tối đa 5 phút.
/// </summary>
internal sealed class ApiKeyValidator(IMongoDatabase database, IMemoryCache cache, TimeProvider clock) : IApiKeyValidator
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan LastUsedResolution = TimeSpan.FromMinutes(1);

    private readonly IMongoCollection<ApiKeyDocument> _keys = database.GetCollection<ApiKeyDocument>(CollectionNames.ApiKeys);
    private readonly IMongoCollection<ApplicationDocument> _apps = database.GetCollection<ApplicationDocument>(CollectionNames.Applications);

    public async ValueTask<ApiKeyIdentity?> ValidateAsync(string rawKey, CancellationToken cancellationToken)
    {
        if (!ApiKeyGenerator.LooksValid(rawKey))
            return null;

        var hash = ApiKeyGenerator.Hash(rawKey);
        var identity = await cache.GetOrCreateAsync("apikey:" + hash, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return await LoadAsync(hash, cancellationToken);
        });

        if (identity is not null)
            await TouchLastUsedAsync(identity.KeyId, cancellationToken);

        return identity;
    }

    private async Task<ApiKeyIdentity?> LoadAsync(string hash, CancellationToken ct)
    {
        var key = await _keys.Find(k => k.Hash == hash && k.RevokedAt == null).FirstOrDefaultAsync(ct);
        if (key is null)
            return null;

        var app = await _apps.Find(a => a.Id == key.AppId && a.IsActive).FirstOrDefaultAsync(ct);
        if (app is null)
            return null;

        var r = app.Retention;
        return new ApiKeyIdentity(key.Id.ToString(), app.Id.ToString(), app.Slug, key.Env,
            new RetentionPolicy(r.DebugDays, r.InformationDays, r.WarningDays));
    }

    /// <summary>Cập nhật "lần cuối dùng" tối đa mỗi phút một lần cho mỗi key, tránh ghi DB theo từng request.</summary>
    private async Task TouchLastUsedAsync(string keyId, CancellationToken ct)
    {
        var flag = "apikey-touch:" + keyId;
        if (cache.TryGetValue(flag, out _))
            return;

        cache.Set(flag, true, LastUsedResolution);
        var id = MongoDB.Bson.ObjectId.Parse(keyId);
        await _keys.UpdateOneAsync(k => k.Id == id,
            Builders<ApiKeyDocument>.Update.Set(k => k.LastUsedAt, clock.GetUtcNow().UtcDateTime),
            cancellationToken: ct);
    }

    /// <summary>Xóa cache khi key bị thu hồi hoặc ứng dụng đổi cài đặt, để có hiệu lực ngay trên máy này.</summary>
    internal void Evict(string hash) => cache.Remove("apikey:" + hash);
}
