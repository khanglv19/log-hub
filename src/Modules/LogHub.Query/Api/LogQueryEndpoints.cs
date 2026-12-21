using LogHub.Query.Application;
using LogHub.Shared.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LogHub.Query.Api;

internal static class LogQueryEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/logs")
            .WithTags("Tìm kiếm log")
            .RequireAuthorization(AuthPolicies.Viewer);

        group.MapGet("/", async ([AsParameters] LogSearchRequest request, LogQueryService service, CancellationToken ct) =>
        {
            var (page, errors) = await service.SearchAsync(request, ct);
            return errors is not null ? Results.ValidationProblem(errors) : Results.Ok(page);
        });

        // Live tail qua Server-Sent Events. Sự kiện: "ready", "logs" (mảng log mới), "ping" (giữ kết nối).
        group.MapGet("/stream", (HttpContext http, [AsParameters] LiveTailRequest request, LiveTailService service) =>
        {
            if (service.Validate(request) is { } errors)
                return Results.ValidationProblem(errors);

            var slot = service.TryAcquire();
            if (slot is null)
                return Results.Problem("Đã đủ số kết nối live tail, thử lại sau.", statusCode: StatusCodes.Status429TooManyRequests);
            http.Response.RegisterForDispose(slot);
            http.Response.Headers["X-Accel-Buffering"] = "no";
            return TypedResults.ServerSentEvents(service.StreamAsync(request, http.RequestAborted));
        }).WithName("LiveTail");

        group.MapGet("/{id}", async (string id, LogQueryService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { } log ? Results.Ok(log) : Results.NotFound());

        routes.MapGet("/api/v1/stats/overview", async ([AsParameters] StatsRequest request, StatsService service, CancellationToken ct) =>
            {
                var (result, errors) = await service.OverviewAsync(request, ct);
                return errors is not null ? Results.ValidationProblem(errors) : Results.Ok(result);
            })
            .WithTags("Thống kê")
            .RequireAuthorization(AuthPolicies.Viewer);
    }
}
