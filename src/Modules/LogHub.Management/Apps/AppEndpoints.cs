using LogHub.Shared.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LogHub.Management.Apps;

internal static class AppEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/apps")
            .WithTags("Ứng dụng & API key")
            .RequireAuthorization(AuthPolicies.Viewer);

        group.MapGet("/", async (AppService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)));

        group.MapGet("/{id}", async (string id, AppService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { } app ? Results.Ok(app) : Results.NotFound());

        group.MapPost("/", async (CreateAppRequest request, AppService service, CancellationToken ct) =>
        {
            var errors = AppValidation.ValidateCreate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var (app, error) = await service.CreateAsync(request, ct);
            return error == AppError.SlugTaken
                ? Results.ValidationProblem(new Dictionary<string, string[]> { ["slug"] = ["Mã ứng dụng đã tồn tại."] })
                : Results.Created($"/api/v1/apps/{app!.Id}", app);
        }).RequireAuthorization(AuthPolicies.Admin);

        group.MapPut("/{id}", async (string id, UpdateAppRequest request, AppService service, CancellationToken ct) =>
        {
            var errors = AppValidation.ValidateUpdate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var (app, error) = await service.UpdateAsync(id, request, ct);
            return error == AppError.NotFound ? Results.NotFound() : Results.Ok(app);
        }).RequireAuthorization(AuthPolicies.Admin);

        group.MapGet("/{id}/keys", async (string id, AppService service, CancellationToken ct) =>
            await service.ListKeysAsync(id, ct) is { } keys ? Results.Ok(keys) : Results.NotFound());

        group.MapPost("/{id}/keys", async (string id, CreateApiKeyRequest request, AppService service, CancellationToken ct) =>
        {
            var errors = AppValidation.ValidateKey(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            return await service.CreateKeyAsync(id, request, ct) is { } created
                ? Results.Ok(created)
                : Results.NotFound();
        }).RequireAuthorization(AuthPolicies.Admin);

        group.MapDelete("/{id}/keys/{keyId}", async (string id, string keyId, AppService service, CancellationToken ct) =>
            await service.RevokeKeyAsync(id, keyId, ct) ? Results.NoContent() : Results.NotFound())
            .RequireAuthorization(AuthPolicies.Admin);
    }
}
