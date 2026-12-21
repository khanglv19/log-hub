using System.Threading.RateLimiting;
using LogHub.Ingestion.Application;
using LogHub.Shared.Contracts;
using LogHub.Shared.Logs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;

namespace LogHub.Ingestion.Api;

internal static class IngestEndpoints
{
    public const string ApiKeyHeader = "X-Api-Key";
    private const int MaxErrorsReturned = 20;

    public static void Map(IEndpointRouteBuilder routes, IngestionOptions options)
    {
        routes.MapPost("/api/v1/logs", Ingest)
            .WithTags("Nhận log")
            .WithSummary("Nhận một lô log (xác thực bằng header X-Api-Key)")
            .WithMetadata(new RequestSizeLimitAttribute(options.MaxRequestBytes))
            .AllowAnonymous()
            .Produces<IngestResponse>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        routes.MapGet("/api/v1/ingestion/status", (IngestionQueue queue, IngestionStats stats) =>
                Results.Ok(new IngestionStatusDto(queue.Pending, queue.Capacity, stats.Accepted, stats.Rejected,
                    stats.Throttled, stats.Written, stats.Failed, stats.LastFlushAt)))
            .WithTags("Nhận log")
            .RequireAuthorization(AuthPolicies.Admin);
    }

    private static async Task<IResult> Ingest(
        HttpRequest request,
        [FromBody] List<IngestEvent>? events,
        IApiKeyValidator validator,
        LogNormalizer normalizer,
        IngestionQueue queue,
        IngestionStats stats,
        IngestRateLimiter rateLimiter,
        IOptions<IngestionOptions> options,
        TimeProvider clock,
        CancellationToken ct)
    {
        var rawKey = request.Headers[ApiKeyHeader].ToString();
        var identity = string.IsNullOrEmpty(rawKey) ? null : await validator.ValidateAsync(rawKey, ct);
        if (identity is null)
            return Results.Problem("API key không hợp lệ hoặc đã bị thu hồi.", statusCode: StatusCodes.Status401Unauthorized);

        if (events is null || events.Count == 0)
            return Results.Problem("Thân request phải là mảng JSON có ít nhất một log.", statusCode: StatusCodes.Status400BadRequest);

        if (events.Count > options.Value.MaxEventsPerRequest)
            return Results.Problem($"Tối đa {options.Value.MaxEventsPerRequest} log mỗi request.", statusCode: StatusCodes.Status400BadRequest);

        using var lease = rateLimiter.Acquire(identity.KeyId, events.Count);
        if (!lease.IsAcquired)
        {
            stats.AddThrottled(events.Count);
            return TooManyRequests("Vượt giới hạn tốc độ của API key.", lease.TryGetMetadata(MetadataName.RetryAfter, out var after) ? after : TimeSpan.FromSeconds(1));
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var documents = new List<LogDocument>(events.Count);
        var errors = new List<IngestError>();
        for (var i = 0; i < events.Count; i++)
        {
            var (doc, error) = normalizer.Normalize(events[i], identity, now);
            if (doc is not null)
                documents.Add(doc);
            else if (errors.Count < MaxErrorsReturned)
                errors.Add(new IngestError(i, error!));
        }

        var rejected = events.Count - documents.Count;
        if (documents.Count > 0 && !queue.TryEnqueue(documents))
        {
            stats.AddThrottled(documents.Count);
            return TooManyRequests("LogHub đang quá tải, hãy gửi lại sau.", TimeSpan.FromSeconds(5));
        }

        stats.AddAccepted(documents.Count);
        stats.AddRejected(rejected);
        return Results.Json(new IngestResponse(documents.Count, rejected, errors), statusCode: StatusCodes.Status202Accepted);
    }

    private static IResult TooManyRequests(string detail, TimeSpan retryAfter)
        => new RetryAfterResult(Results.Problem(detail, statusCode: StatusCodes.Status429TooManyRequests), retryAfter);

    private sealed class RetryAfterResult(IResult inner, TimeSpan retryAfter) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
            return inner.ExecuteAsync(httpContext);
        }
    }
}
