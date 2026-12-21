using System.Buffers.Binary;
using MongoDB.Bson;

namespace LogHub.Query.Application;

/// <summary>
/// Con trỏ phân trang keyset theo (ts, _id). Khác với skip, truy vấn trang thứ 1.000 vẫn chỉ đọc đúng số dòng cần lấy.
/// Mã hóa base64url của 8 byte ticks + 12 byte ObjectId.
/// </summary>
public readonly record struct LogCursor(DateTime Timestamp, ObjectId Id)
{
    public string Encode()
    {
        Span<byte> bytes = stackalloc byte[20];
        BinaryPrimitives.WriteInt64BigEndian(bytes, Timestamp.Ticks);
        Id.ToByteArray().CopyTo(bytes[8..]);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    public static bool TryDecode(string? value, out LogCursor cursor)
    {
        cursor = default;
        if (string.IsNullOrEmpty(value) || value.Length > 40)
            return false;

        var base64 = value.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
        Span<byte> bytes = stackalloc byte[30];
        if (!Convert.TryFromBase64String(base64, bytes, out var written) || written != 20)
            return false;

        var ticks = BinaryPrimitives.ReadInt64BigEndian(bytes);
        if (ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks)
            return false;

        cursor = new LogCursor(new DateTime(ticks, DateTimeKind.Utc), new ObjectId(bytes[8..20].ToArray()));
        return true;
    }
}
