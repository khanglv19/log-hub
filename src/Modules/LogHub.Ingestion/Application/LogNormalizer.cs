using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using LogHub.Shared.Contracts;
using LogHub.Shared.Logs;
using MongoDB.Bson;

namespace LogHub.Ingestion.Application;

/// <summary>
/// Kiểm tra và chuẩn hóa một log nhận được thành tài liệu MongoDB. Hàm thuần (không I/O) để test dễ.
/// </summary>
public sealed partial class LogNormalizer(IngestionOptions options)
{
    private const int MaxPropertyDepth = 5;
    private const int MaxProperties = 100;
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(5);

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();

    [GeneratedRegex(@"^[A-Za-z_][\w.`+]*(Exception|Error)\b")]
    private static partial Regex ExceptionType();

    public (LogDocument? Document, string? Error) Normalize(IngestEvent e, ApiKeyIdentity identity, DateTime now)
    {
        if (!LogLevelParser.TryParse(e.Level, out var level))
            return (null, $"Mức độ '{e.Level}' không hợp lệ.");

        var template = NullIfEmpty(e.MessageTemplate);
        var message = NullIfEmpty(e.Message) ?? template;
        if (message is null)
            return (null, "Thiếu message hoặc messageTemplate.");

        var ts = e.Timestamp?.UtcDateTime ?? now;
        if (ts > now + MaxClockSkew)
            ts = now; // đồng hồ máy gửi chạy nhanh: không để log "ở tương lai" làm sai biểu đồ

        var props = ConvertProperties(e.Properties, out var sourceContext, out var host);

        return (new LogDocument
        {
            Id = ObjectId.GenerateNewId(),
            Timestamp = ts,
            ReceivedAt = now,
            App = identity.AppSlug,
            Env = identity.Env,
            Level = level,
            MessageTemplate = template is null ? null : Truncate(template, options.MaxMessageLength),
            TemplateHash = TemplateHash(template, message),
            Message = Truncate(message, options.MaxMessageLength),
            Exception = ParseException(e.Exception),
            SourceContext = sourceContext,
            Host = host,
            TraceId = NullIfEmpty(e.TraceId),
            SpanId = NullIfEmpty(e.SpanId),
            Properties = props,
            ExpireAt = ts.AddDays(identity.Retention.DaysFor(level)),
        }, null);
    }

    /// <summary>
    /// Hash dùng để gom các log cùng mẫu. Có template thì hash template (vd: "Không lưu được hóa đơn {InvoiceNo}");
    /// không có thì hash message sau khi thay chữ số bằng '#', để "Đơn 123 lỗi" và "Đơn 456 lỗi" về cùng nhóm.
    /// </summary>
    public static string TemplateHash(string? template, string message)
    {
        var basis = template ?? Digits().Replace(message, "#");
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(basis));
        return Convert.ToHexStringLower(bytes, 0, 8);
    }

    public ExceptionInfo? ParseException(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        raw = Truncate(raw, options.MaxExceptionLength);
        var firstLine = raw.AsSpan().TrimStart();
        var newline = firstLine.IndexOfAny('\r', '\n');
        if (newline >= 0)
            firstLine = firstLine[..newline];

        string? type = null, message = null;
        var line = firstLine.ToString();
        var match = ExceptionType().Match(line);
        if (match.Success)
        {
            type = match.Value;
            var rest = line[match.Length..].TrimStart(':', ' ');
            message = rest.Length == 0 ? null : rest;
        }
        else
        {
            message = line;
        }

        return new ExceptionInfo { Type = type, Message = message, Raw = raw };
    }

    private BsonDocument? ConvertProperties(Dictionary<string, JsonElement>? properties, out string? sourceContext, out string? host)
    {
        sourceContext = null;
        host = null;
        if (properties is null || properties.Count == 0)
            return null;

        var doc = new BsonDocument();
        foreach (var (key, value) in properties.Take(MaxProperties))
        {
            if (key == "SourceContext" && value.ValueKind == JsonValueKind.String)
            {
                sourceContext = value.GetString();
                continue;
            }
            if (key == "MachineName" && value.ValueKind == JsonValueKind.String)
            {
                host = value.GetString();
                continue;
            }
            doc[SafeKey(key)] = ToBson(value, 1);
        }

        if (properties.Count > MaxProperties)
            doc["_truncated"] = properties.Count - MaxProperties;

        return doc.ElementCount == 0 ? null : doc;
    }

    private BsonValue ToBson(JsonElement e, int depth)
    {
        if (depth > MaxPropertyDepth)
            return new BsonString(Truncate(e.GetRawText(), options.MaxPropertyStringLength));

        switch (e.ValueKind)
        {
            case JsonValueKind.String:
                return new BsonString(Truncate(e.GetString()!, options.MaxPropertyStringLength));
            case JsonValueKind.Number:
                if (e.TryGetInt32(out var i)) return new BsonInt32(i);
                if (e.TryGetInt64(out var l)) return new BsonInt64(l);
                return new BsonDouble(e.GetDouble());
            case JsonValueKind.True:
                return BsonBoolean.True;
            case JsonValueKind.False:
                return BsonBoolean.False;
            case JsonValueKind.Array:
                var arr = new BsonArray();
                foreach (var item in e.EnumerateArray().Take(MaxProperties))
                    arr.Add(ToBson(item, depth + 1));
                return arr;
            case JsonValueKind.Object:
                var obj = new BsonDocument();
                foreach (var p in e.EnumerateObject().Take(MaxProperties))
                    obj[SafeKey(p.Name)] = ToBson(p.Value, depth + 1);
                return obj;
            default:
                return BsonNull.Value;
        }
    }

    /// <summary>Tên trường có '.' hoặc bắt đầu bằng '$' gây rắc rối khi truy vấn MongoDB, nên đổi thành '_'.</summary>
    public static string SafeKey(string key)
    {
        if (string.IsNullOrEmpty(key))
            return "_";
        var safe = key.Replace('.', '_');
        return safe[0] == '$' ? "_" + safe[1..] : safe;
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "…[đã cắt]";
}
