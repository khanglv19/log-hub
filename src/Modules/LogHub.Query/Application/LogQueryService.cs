using LogHub.Shared.Logs;
using LogHub.Shared.Mongo;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Driver;

namespace LogHub.Query.Application;

public sealed class LogQueryService(IMongoDatabase database)
{
    public const int DefaultLimit = 100;
    public const int MaxLimit = 500;

    private readonly IMongoCollection<LogDocument> _logs = database.GetCollection<LogDocument>(CollectionNames.Logs);

    public async Task<(LogPageDto? Page, Dictionary<string, string[]>? Errors)> SearchAsync(LogSearchRequest r, CancellationToken ct)
    {
        var errors = new Dictionary<string, string[]>();
        var f = Builders<LogDocument>.Filter;
        var filters = new List<FilterDefinition<LogDocument>>();

        if (!string.IsNullOrWhiteSpace(r.App)) filters.Add(f.Eq(l => l.App, r.App.Trim()));
        if (!string.IsNullOrWhiteSpace(r.Env)) filters.Add(f.Eq(l => l.Env, r.Env.Trim()));
        if (!string.IsNullOrWhiteSpace(r.MinLevel))
        {
            if (LogLevelParser.TryParse(r.MinLevel, out var level))
            {
                if (level > LogLevelNo.Verbose)
                    filters.Add(f.Gte(l => l.Level, level));
            }
            else errors["minLevel"] = ["Mức độ không hợp lệ."];
        }
        if (r.From is { } from) filters.Add(f.Gte(l => l.Timestamp, from.ToUniversalTime()));
        if (r.To is { } to) filters.Add(f.Lt(l => l.Timestamp, to.ToUniversalTime()));
        if (!string.IsNullOrWhiteSpace(r.TraceId)) filters.Add(f.Eq(l => l.TraceId, r.TraceId.Trim()));
        if (!string.IsNullOrWhiteSpace(r.Source)) filters.Add(f.Eq(l => l.SourceContext, r.Source.Trim()));
        if (!string.IsNullOrWhiteSpace(r.TemplateHash)) filters.Add(f.Eq(l => l.TemplateHash, r.TemplateHash.Trim()));
        if (!string.IsNullOrWhiteSpace(r.Q))
        {
            if (r.Q.Length > 200) errors["q"] = ["Chuỗi tìm kiếm tối đa 200 ký tự."];
            else filters.Add(f.Text(r.Q.Trim(), new TextSearchOptions { Language = "none" }));
        }

        if (!string.IsNullOrEmpty(r.Cursor))
        {
            if (LogCursor.TryDecode(r.Cursor, out var c))
            {
                // Lấy các log "cũ hơn" con trỏ theo thứ tự (ts giảm dần, _id giảm dần).
                filters.Add(f.Or(
                    f.Lt(l => l.Timestamp, c.Timestamp),
                    f.And(f.Eq(l => l.Timestamp, c.Timestamp), f.Lt(l => l.Id, c.Id))));
            }
            else errors["cursor"] = ["Con trỏ không hợp lệ."];
        }

        var limit = r.Limit ?? DefaultLimit;
        if (limit is < 1 or > MaxLimit) errors["limit"] = [$"limit phải từ 1 đến {MaxLimit}."];

        if (errors.Count > 0)
            return (null, errors);

        var filter = filters.Count == 0 ? f.Empty : f.And(filters);
        // Lấy dư một dòng để biết còn trang sau hay không.
        var docs = await _logs.Find(filter)
            .SortByDescending(l => l.Timestamp).ThenByDescending(l => l.Id)
            .Limit(limit + 1)
            .Project<LogDocument>(Builders<LogDocument>.Projection.Exclude(l => l.Properties).Exclude("ex.stack"))
            .ToListAsync(ct);

        string? next = null;
        if (docs.Count > limit)
        {
            docs.RemoveAt(docs.Count - 1);
            var last = docs[^1];
            next = new LogCursor(last.Timestamp, last.Id).Encode();
        }

        var items = docs.Select(d => new LogListItemDto(
            d.Id.ToString(), d.Timestamp, d.App, d.Env, (int)d.Level, d.Level.ToString(),
            d.Message, d.SourceContext, d.Exception?.Type, d.TraceId)).ToList();
        return (new LogPageDto(items, next), null);
    }

    public async Task<LogDetailDto?> GetAsync(string id, CancellationToken ct)
    {
        if (!ObjectId.TryParse(id, out var oid))
            return null;
        var d = await _logs.Find(l => l.Id == oid).FirstOrDefaultAsync(ct);
        if (d is null)
            return null;

        var props = d.Properties?.ToJson(new JsonWriterSettings { OutputMode = JsonOutputMode.RelaxedExtendedJson, Indent = true, NewLineChars = "\n" });
        return new LogDetailDto(
            d.Id.ToString(), d.Timestamp, d.ReceivedAt, d.App, d.Env, (int)d.Level, d.Level.ToString(),
            d.MessageTemplate, d.TemplateHash, d.Message,
            d.Exception is null ? null : new ExceptionDto(d.Exception.Type, d.Exception.Message, d.Exception.Raw),
            d.SourceContext, d.Host, d.TraceId, d.SpanId, props, d.ExpireAt);
    }
}
