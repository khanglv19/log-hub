using System.Security.Claims;
using LogHub.Management.Auth;
using LogHub.Shared.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.IdentityModel.JsonWebTokens;

namespace LogHub.Management.Users;

internal static class UserEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/api/v1/users")
            .WithTags("Người dùng")
            .RequireAuthorization(AuthPolicies.Admin);

        group.MapGet("/", async (UserService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)));

        group.MapPost("/", async (CreateUserRequest request, UserService service, CancellationToken ct) =>
        {
            var errors = UserService.ValidateCreate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);
            var (user, error) = await service.CreateAsync(request, ct);
            return error == UserError.UsernameTaken
                ? Results.ValidationProblem(new Dictionary<string, string[]> { ["username"] = ["Tên đăng nhập đã tồn tại."] })
                : Results.Created($"/api/v1/users/{user!.Id}", user);
        });

        group.MapPut("/{id}", async (string id, UpdateUserRequest request, ClaimsPrincipal principal, UserService service, CancellationToken ct) =>
        {
            var errors = UserService.ValidateUpdate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);
            var (user, error) = await service.UpdateAsync(id, principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? "", request, ct);
            return error switch
            {
                UserError.NotFound => Results.NotFound(),
                UserError.SelfLockout => Results.Problem("Không thể tự khóa hoặc tự bỏ quyền quản trị của chính mình.", statusCode: StatusCodes.Status409Conflict),
                _ => Results.Ok(user),
            };
        });

        group.MapPost("/{id}/reset-password", async (string id, ResetPasswordRequest request, UserService service, CancellationToken ct) =>
        {
            var errors = new Dictionary<string, string[]>();
            UserService.ValidatePassword(request.Password, "password", errors);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);
            return await service.ResetPasswordAsync(id, request.Password, ct) == UserError.NotFound ? Results.NotFound() : Results.NoContent();
        });

        // Tự đổi mật khẩu: trả về cặp token mới vì mọi phiên cũ (kể cả phiên hiện tại) đã bị thu hồi.
        routes.MapPost("/api/v1/auth/change-password", async (ChangePasswordRequest request, ClaimsPrincipal principal,
            UserService users, AuthService auth, CancellationToken ct) =>
        {
            var errors = new Dictionary<string, string[]>();
            UserService.ValidatePassword(request.NewPassword, "newPassword", errors);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);

            var (user, error) = await users.ChangeOwnPasswordAsync(principal.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? "", request, ct);
            return error switch
            {
                UserError.WrongPassword => Results.ValidationProblem(new Dictionary<string, string[]> { ["currentPassword"] = ["Mật khẩu hiện tại không đúng."] }),
                UserError.NotFound => Results.Unauthorized(),
                _ => Results.Ok(await auth.IssueAsync(user!, ct)),
            };
        })
        .WithTags("Đăng nhập")
        .RequireAuthorization(AuthPolicies.Viewer)
        .RequireRateLimiting(AuthEndpoints.LoginRateLimitPolicy);
    }
}
