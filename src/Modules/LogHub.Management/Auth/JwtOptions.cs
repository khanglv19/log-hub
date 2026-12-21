namespace LogHub.Management.Auth;

public sealed class JwtOptions
{
    public const string Section = "Jwt";

    public string Issuer { get; set; } = "loghub";

    public string Audience { get; set; } = "loghub-dashboard";

    /// <summary>Khóa ký HMAC-SHA256, tối thiểu 32 ký tự. Đặt qua biến môi trường Jwt__SigningKey, không ghi vào repo.</summary>
    public string SigningKey { get; set; } = "";

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 7;
}

public sealed class SeedOptions
{
    public const string Section = "Seed";

    public string AdminUsername { get; set; } = "admin";

    /// <summary>Mật khẩu Admin cho lần chạy đầu. Để trống thì hệ thống tự sinh và in ra log một lần.</summary>
    public string? AdminPassword { get; set; }
}
