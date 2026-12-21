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

        group.MapGet("/{id}", async (string id, LogQueryService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { } log ? Results.Ok(log) : Results.NotFound());
    }
}
