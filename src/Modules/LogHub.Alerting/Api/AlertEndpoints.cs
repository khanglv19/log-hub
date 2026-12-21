using System.Security.Claims;
using LogHub.Alerting.Application;
using LogHub.Shared.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LogHub.Alerting.Api;

internal static class AlertEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var rules = routes.MapGroup("/api/v1/alert-rules")
            .WithTags("Cảnh báo")
            .RequireAuthorization(AuthPolicies.Viewer);

        rules.MapGet("/", async (AlertRuleService service, CancellationToken ct) => Results.Ok(await service.ListAsync(ct)));

        rules.MapGet("/{id}", async (string id, AlertRuleService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { } rule ? Results.Ok(rule) : Results.NotFound());

        rules.MapPost("/", async (AlertRuleRequest request, AlertRuleService service, CancellationToken ct) =>
        {
            var errors = AlertValidation.Validate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);
            var rule = await service.CreateAsync(request, ct);
            return Results.Created($"/api/v1/alert-rules/{rule.Id}", rule);
        }).RequireAuthorization(AuthPolicies.Admin);

        rules.MapPut("/{id}", async (string id, AlertRuleRequest request, AlertRuleService service, CancellationToken ct) =>
        {
            var errors = AlertValidation.Validate(request);
            if (errors.Count > 0)
                return Results.ValidationProblem(errors);
            return await service.UpdateAsync(id, request, ct) is { } rule ? Results.Ok(rule) : Results.NotFound();
        }).RequireAuthorization(AuthPolicies.Admin);

        rules.MapDelete("/{id}", async (string id, AlertRuleService service, CancellationToken ct) =>
            await service.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound())
            .RequireAuthorization(AuthPolicies.Admin);

        // Gửi tin thử tới một chat (chưa cần lưu luật).
        rules.MapPost("/test", async (TestTelegramRequest request, AlertRuleService service, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.ChatId))
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["telegramChatId"] = ["Nhập chat id trước khi gửi thử."] });
            return Results.Ok(await service.SendTestAsync(request.ChatId, request.RuleName ?? "Thử", ct));
        }).RequireAuthorization(AuthPolicies.Admin);

        var alerts = routes.MapGroup("/api/v1/alerts")
            .WithTags("Cảnh báo")
            .RequireAuthorization(AuthPolicies.Viewer);

        alerts.MapGet("/", async (string? status, string? before, int? limit, AlertService service, CancellationToken ct) =>
            Results.Ok(await service.ListAsync(status, before, limit ?? 50, ct)));

        alerts.MapGet("/summary", async (AlertService service, CancellationToken ct) =>
            Results.Ok(new { open = await service.CountOpenAsync(ct) }));

        alerts.MapGet("/{id}", async (string id, AlertService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { } alert ? Results.Ok(alert) : Results.NotFound());

        // Người chỉ xem cũng được đánh dấu "đã xử lý": họ thường là người trực lỗi.
        alerts.MapPost("/{id}/ack", async (string id, ClaimsPrincipal user, AlertService service, CancellationToken ct) =>
            await service.AcknowledgeAsync(id, user.Identity?.Name ?? "?", ct) is { } alert ? Results.Ok(alert) : Results.NotFound());

        alerts.MapPost("/ack-all", async (ClaimsPrincipal user, AlertService service, CancellationToken ct) =>
            Results.Ok(new { acknowledged = await service.AcknowledgeAllAsync(user.Identity?.Name ?? "?", ct) }));

        routes.MapGet("/api/v1/alerting/telegram", async (ITelegramClient telegram, CancellationToken ct) =>
                Results.Ok(await telegram.GetStatusAsync(ct)))
            .WithTags("Cảnh báo")
            .RequireAuthorization(AuthPolicies.Admin);

        routes.MapGet("/api/v1/alerting/telegram/chats", async (ITelegramClient telegram, CancellationToken ct) =>
                Results.Ok(await telegram.GetRecentChatsAsync(ct)))
            .WithTags("Cảnh báo")
            .RequireAuthorization(AuthPolicies.Admin);
    }
}

public sealed record TestTelegramRequest(string? ChatId, string? RuleName);
