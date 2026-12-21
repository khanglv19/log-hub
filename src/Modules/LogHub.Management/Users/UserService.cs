using System.Text.RegularExpressions;
using LogHub.Management.Auth;
using LogHub.Shared.Contracts;
using LogHub.Shared.Mongo;
using Microsoft.AspNetCore.Identity;
using MongoDB.Bson;
using MongoDB.Driver;

namespace LogHub.Management.Users;

public enum UserError
{
    None,
    NotFound,
    UsernameTaken,
    /// <summary>Không được tự khóa hay tự hạ quyền chính mình (tránh mất quyền quản trị).</summary>
    SelfLockout,
    WrongPassword,
}

/// <summary>Quản lý tài khoản dashboard: Admin tạo/sửa/khóa tài khoản và đặt lại mật khẩu; ai cũng tự đổi được mật khẩu.</summary>
internal sealed partial class UserService(IMongoDatabase database, IPasswordHasher<UserDocument> hasher, TimeProvider clock)
{
    public const int MinPasswordLength = 8;

    private readonly IMongoCollection<UserDocument> _users = database.GetCollection<UserDocument>(CollectionNames.Users);
    private readonly IMongoCollection<RefreshTokenDocument> _refresh = database.GetCollection<RefreshTokenDocument>(CollectionNames.RefreshTokens);

    [GeneratedRegex("^[a-z0-9._-]{3,32}$")]
    private static partial Regex UsernameRegex();

    public static Dictionary<string, string[]> ValidateCreate(CreateUserRequest r)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(r.Username) || !UsernameRegex().IsMatch(r.Username.Trim().ToLowerInvariant()))
            errors["username"] = ["Tên đăng nhập dài 3–32 ký tự, gồm chữ thường, số, dấu chấm, gạch dưới hoặc gạch ngang."];
        ValidateProfile(r.DisplayName, r.Role, errors);
        ValidatePassword(r.Password, "password", errors);
        return errors;
    }

    public static Dictionary<string, string[]> ValidateUpdate(UpdateUserRequest r)
    {
        var errors = new Dictionary<string, string[]>();
        ValidateProfile(r.DisplayName, r.Role, errors);
        return errors;
    }

    public static void ValidatePassword(string? password, string field, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength || password.Length > 128)
            errors[field] = [$"Mật khẩu dài {MinPasswordLength}–128 ký tự."];
    }

    private static void ValidateProfile(string? displayName, string? role, Dictionary<string, string[]> errors)
    {
        if (string.IsNullOrWhiteSpace(displayName) || displayName.Trim().Length > 60)
            errors["displayName"] = ["Tên hiển thị bắt buộc, tối đa 60 ký tự."];
        if (role is not (Roles.Admin or Roles.Viewer))
            errors["role"] = ["Vai trò là Admin hoặc Viewer."];
    }

    public async Task<IReadOnlyList<UserListItemDto>> ListAsync(CancellationToken ct) =>
        (await _users.Find(FilterDefinition<UserDocument>.Empty).SortBy(u => u.Username).ToListAsync(ct)).Select(ToDto).ToList();

    public async Task<(UserListItemDto? User, UserError Error)> CreateAsync(CreateUserRequest r, CancellationToken ct)
    {
        var user = new UserDocument
        {
            Id = ObjectId.GenerateNewId(),
            Username = r.Username.Trim().ToLowerInvariant(),
            DisplayName = r.DisplayName.Trim(),
            Role = r.Role,
            IsActive = true,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        user.PasswordHash = hasher.HashPassword(user, r.Password);
        try
        {
            await _users.InsertOneAsync(user, cancellationToken: ct);
        }
        catch (MongoWriteException ex) when (ex.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return (null, UserError.UsernameTaken);
        }
        return (ToDto(user), UserError.None);
    }

    public async Task<(UserListItemDto? User, UserError Error)> UpdateAsync(string id, string currentUserId, UpdateUserRequest r, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out var oid))
            return (null, UserError.NotFound);
        if (id == currentUserId && (!r.IsActive || r.Role != Roles.Admin))
            return (null, UserError.SelfLockout);

        var user = await _users.FindOneAndUpdateAsync(
            Builders<UserDocument>.Filter.Eq(u => u.Id, oid),
            Builders<UserDocument>.Update.Set(u => u.DisplayName, r.DisplayName.Trim()).Set(u => u.Role, r.Role).Set(u => u.IsActive, r.IsActive),
            new FindOneAndUpdateOptions<UserDocument> { ReturnDocument = ReturnDocument.After }, ct);
        if (user is null)
            return (null, UserError.NotFound);

        // Khóa tài khoản hoặc đổi vai trò: thu hồi mọi phiên để quyền mới có hiệu lực ngay khi access token (15 phút) hết hạn.
        await _refresh.DeleteManyAsync(t => t.UserId == oid, ct);
        return (ToDto(user), UserError.None);
    }

    public async Task<UserError> ResetPasswordAsync(string id, string password, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out var oid) || await _users.Find(u => u.Id == oid).FirstOrDefaultAsync(ct) is not { } user)
            return UserError.NotFound;
        await _users.UpdateOneAsync(u => u.Id == oid, Builders<UserDocument>.Update.Set(u => u.PasswordHash, hasher.HashPassword(user, password)), cancellationToken: ct);
        await _refresh.DeleteManyAsync(t => t.UserId == oid, ct);
        return UserError.None;
    }

    /// <summary>Tự đổi mật khẩu: kiểm tra mật khẩu cũ, rồi đăng xuất mọi phiên khác.</summary>
    public async Task<(UserDocument? User, UserError Error)> ChangeOwnPasswordAsync(string userId, ChangePasswordRequest r, CancellationToken ct)
    {
        if (!ObjectId.TryParse(userId, out var oid) || await _users.Find(u => u.Id == oid && u.IsActive).FirstOrDefaultAsync(ct) is not { } user)
            return (null, UserError.NotFound);
        if (hasher.VerifyHashedPassword(user, user.PasswordHash, r.CurrentPassword ?? "") == PasswordVerificationResult.Failed)
            return (null, UserError.WrongPassword);

        user.PasswordHash = hasher.HashPassword(user, r.NewPassword);
        await _users.UpdateOneAsync(u => u.Id == oid, Builders<UserDocument>.Update.Set(u => u.PasswordHash, user.PasswordHash), cancellationToken: ct);
        await _refresh.DeleteManyAsync(t => t.UserId == oid, ct);
        return (user, UserError.None);
    }

    private static UserListItemDto ToDto(UserDocument u) => new(u.Id.ToString(), u.Username, u.DisplayName, u.Role, u.IsActive, u.CreatedAt, u.LastLoginAt);
}
