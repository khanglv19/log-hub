using System.Security.Cryptography;
using LogHub.Shared.Contracts;
using LogHub.Shared.Mongo;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LogHub.Management.Auth;

/// <summary>Lần chạy đầu (chưa có người dùng nào) thì tạo tài khoản Admin.</summary>
internal sealed class AdminSeeder(
    IMongoDatabase database,
    IPasswordHasher<UserDocument> hasher,
    IOptions<SeedOptions> options,
    TimeProvider clock,
    ILogger<AdminSeeder> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var users = database.GetCollection<UserDocument>(CollectionNames.Users);
        if (await users.Find(FilterDefinition<UserDocument>.Empty).AnyAsync(cancellationToken))
            return;

        var seed = options.Value;
        var password = seed.AdminPassword;
        var generated = string.IsNullOrWhiteSpace(password);
        if (generated)
            password = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789", 16);

        var user = new UserDocument
        {
            Id = ObjectId.GenerateNewId(),
            Username = seed.AdminUsername.Trim().ToLowerInvariant(),
            DisplayName = "Quản trị viên",
            Role = Roles.Admin,
            IsActive = true,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        user.PasswordHash = hasher.HashPassword(user, password!);

        try
        {
            await users.InsertOneAsync(user, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return; // một tiến trình khác vừa tạo
        }

        if (generated)
            logger.LogWarning("Đã tạo tài khoản {Username} với mật khẩu tự sinh: {Password} — hãy đổi ngay hoặc đặt Seed__AdminPassword.", user.Username, password);
        else
            logger.LogInformation("Đã tạo tài khoản quản trị {Username}", user.Username);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
