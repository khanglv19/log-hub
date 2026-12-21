namespace LogHub.Management.Users;

public sealed record UserListItemDto(string Id, string Username, string DisplayName, string Role, bool IsActive, DateTime CreatedAt, DateTime? LastLoginAt);

public sealed record CreateUserRequest(string Username, string DisplayName, string Role, string Password);

public sealed record UpdateUserRequest(string DisplayName, string Role, bool IsActive);

public sealed record ResetPasswordRequest(string Password);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
