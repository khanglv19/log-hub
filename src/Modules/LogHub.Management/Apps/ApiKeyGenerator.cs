using System.Security.Cryptography;
using System.Text;

namespace LogHub.Management.Apps;

public static class ApiKeyGenerator
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
    public const int RandomLength = 32;
    public const int DisplayPrefixLength = 12;

    /// <summary>
    /// Tạo key dạng <c>lh_live_xxx</c> (production) hoặc <c>lh_test_xxx</c> (môi trường khác).
    /// Tiền tố cố định giúp công cụ quét bí mật (GitHub secret scanning...) nhận ra key nếu lỡ bị lộ.
    /// </summary>
    public static string Generate(string env)
    {
        var prefix = string.Equals(env, "production", StringComparison.OrdinalIgnoreCase) ? "lh_live_" : "lh_test_";
        return prefix + RandomNumberGenerator.GetString(Alphabet, RandomLength);
    }

    public static string Hash(string rawKey)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawKey)));

    public static string DisplayPrefix(string rawKey)
        => rawKey.Length <= DisplayPrefixLength ? rawKey : rawKey[..DisplayPrefixLength];

    public static bool LooksValid(string? rawKey)
        => rawKey is { Length: 8 + RandomLength }
           && (rawKey.StartsWith("lh_live_", StringComparison.Ordinal) || rawKey.StartsWith("lh_test_", StringComparison.Ordinal));
}
