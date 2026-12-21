using LogHub.Shared.Mongo;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LogHub.Management.Auth;

internal sealed class AuthService(
    IMongoDatabase database,
    TokenService tokens,
    IPasswordHasher<UserDocument> hasher,
    IOptions<JwtOptions> jwt,
    TimeProvider clock,
    ILogger<AuthService> logger)
{
    private readonly IMongoCollection<UserDocument> _users = database.GetCollection<UserDocument>(CollectionNames.Users);
    private readonly IMongoCollection<RefreshTokenDocument> _refresh = database.GetCollection<RefreshTokenDocument>(CollectionNames.RefreshTokens);

    public async Task<AuthResponse?> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var username = (request.Username ?? "").Trim().ToLowerInvariant();
        var user = await _users.Find(u => u.Username == username && u.IsActive).FirstOrDefaultAsync(ct);
        if (user is null || string.IsNullOrEmpty(request.Password))
        {
            logger.LogWarning("Đăng nhập thất bại cho {Username}", username);
            return null;
        }

        var result = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
        {
            logger.LogWarning("Đăng nhập thất bại cho {Username}", username);
            return null;
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var update = Builders<UserDocument>.Update.Set(u => u.LastLoginAt, now);
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            update = update.Set(u => u.PasswordHash, hasher.HashPassword(user, request.Password));
        await _users.UpdateOneAsync(u => u.Id == user.Id, update, cancellationToken: ct);

        logger.LogInformation("{Username} đăng nhập", username);
        return await IssueAsync(user, ct);
    }

    public async Task<AuthResponse?> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return null;

        var now = clock.GetUtcNow().UtcDateTime;
        var hash = TokenService.HashRefreshToken(refreshToken);

        // Đánh dấu "đã dùng" một cách nguyên tử: hai request cùng lúc với cùng token thì chỉ một request thành công.
        var token = await _refresh.FindOneAndUpdateAsync<RefreshTokenDocument>(
            t => t.Hash == hash && t.UsedAt == null && t.ExpiresAt > now,
            Builders<RefreshTokenDocument>.Update.Set(t => t.UsedAt, now),
            cancellationToken: ct);

        if (token is null)
        {
            var reused = await _refresh.Find(t => t.Hash == hash && t.UsedAt != null).FirstOrDefaultAsync(ct);
            if (reused is not null)
            {
                logger.LogWarning("Refresh token đã dùng bị gửi lại, thu hồi mọi phiên của người dùng {UserId}", reused.UserId);
                await _refresh.DeleteManyAsync(t => t.UserId == reused.UserId, ct);
            }
            return null;
        }

        var user = await _users.Find(u => u.Id == token.UserId && u.IsActive).FirstOrDefaultAsync(ct);
        return user is null ? null : await IssueAsync(user, ct);
    }

    public Task LogoutAsync(string refreshToken, CancellationToken ct)
    {
        var hash = TokenService.HashRefreshToken(refreshToken ?? "");
        return _refresh.DeleteOneAsync(t => t.Hash == hash, ct);
    }

    public async Task<UserDto?> GetUserAsync(string userId, CancellationToken ct)
    {
        if (!ObjectId.TryParse(userId, out var id))
            return null;
        var user = await _users.Find(u => u.Id == id && u.IsActive).FirstOrDefaultAsync(ct);
        return user is null ? null : ToDto(user);
    }

    private async Task<AuthResponse> IssueAsync(UserDocument user, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var access = tokens.CreateAccessToken(user);
        var refresh = TokenService.CreateRefreshToken();
        var refreshExpires = now.AddDays(jwt.Value.RefreshTokenDays);

        await _refresh.InsertOneAsync(new RefreshTokenDocument
        {
            Id = ObjectId.GenerateNewId(),
            UserId = user.Id,
            Hash = TokenService.HashRefreshToken(refresh),
            CreatedAt = now,
            ExpiresAt = refreshExpires,
        }, cancellationToken: ct);

        return new AuthResponse(access.Token, access.ExpiresAt, refresh, refreshExpires, ToDto(user));
    }

    private static UserDto ToDto(UserDocument u) => new(u.Id.ToString(), u.Username, u.DisplayName, u.Role);
}
