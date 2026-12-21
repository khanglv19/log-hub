using System.Security.Claims;
using LogHub.Shared.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.IdentityModel.JsonWebTokens;

namespace LogHub.Management.Auth;

internal static class AuthEndpoints
{
    public const string LoginRateLimitPolicy = "login";

    public static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/auth").WithTags("Đăng nhập");

        group.MapPost("/login", async (LoginRequest request, AuthService auth, CancellationToken ct) =>
            await auth.LoginAsync(request, ct) is { } response
                ? Results.Ok(response)
                : Results.Problem("Sai tên đăng nhập hoặc mật khẩu.", statusCode: StatusCodes.Status401Unauthorized))
            .RequireRateLimiting(LoginRateLimitPolicy);

        group.MapPost("/refresh", async (RefreshRequest request, AuthService auth, CancellationToken ct) =>
            await auth.RefreshAsync(request.RefreshToken, ct) is { } response
                ? Results.Ok(response)
                : Results.Problem("Phiên đăng nhập đã hết hạn.", statusCode: StatusCodes.Status401Unauthorized))
            .RequireRateLimiting(LoginRateLimitPolicy);

        group.MapPost("/logout", async (RefreshRequest request, AuthService auth, CancellationToken ct) =>
        {
            await auth.LogoutAsync(request.RefreshToken, ct);
            return Results.NoContent();
        });

        group.MapGet("/me", async (ClaimsPrincipal principal, AuthService auth, CancellationToken ct) =>
        {
            var id = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
            return id is not null && await auth.GetUserAsync(id, ct) is { } user ? Results.Ok(user) : Results.Unauthorized();
        }).RequireAuthorization(AuthPolicies.Viewer);
    }
}
