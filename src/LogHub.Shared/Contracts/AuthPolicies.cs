namespace LogHub.Shared.Contracts;

public static class AuthPolicies
{
    /// <summary>Người dùng dashboard đã đăng nhập (Admin hoặc Viewer).</summary>
    public const string Viewer = "viewer";

    /// <summary>Chỉ Admin.</summary>
    public const string Admin = "admin";
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string Viewer = "Viewer";

    public static bool IsValid(string? role) => role is Admin or Viewer;
}
