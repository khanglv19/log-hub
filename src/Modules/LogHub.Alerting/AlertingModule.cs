using LogHub.Alerting.Api;
using LogHub.Alerting.Application;
using LogHub.Alerting.Infrastructure;
using LogHub.Shared.Mongo;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace LogHub.Alerting;

/// <summary>
/// Module Alerting: luật cảnh báo, bộ đánh giá trên Change Stream của logs, lịch sử cảnh báo và gửi Telegram.
/// </summary>
public static class AlertingModule
{
    public static IServiceCollection AddAlertingModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AlertingOptions>(configuration.GetSection(AlertingOptions.Section));
        services.Configure<TelegramOptions>(configuration.GetSection(TelegramOptions.Section));

        services.AddSingleton<IMongoSchemaSetup, AlertingSchemaSetup>();
        services.AddSingleton<RuleCache>();
        services.AddSingleton(sp => new AlertRuleService(
            sp.GetRequiredService<IMongoDatabase>(), sp.GetRequiredService<RuleCache>(),
            sp.GetRequiredService<ITelegramClient>(), sp.GetRequiredService<TimeProvider>()));
        services.AddSingleton<AlertService>();

        // Token bot nằm trong URL: tắt log của HttpClient để token không bao giờ bị ghi ra log.
        services.AddHttpClient(TelegramClient.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(15)).RemoveAllLoggers();
        services.AddSingleton<ITelegramClient, TelegramClient>();

        services.AddHostedService<AlertEvaluator>();
        services.AddHostedService<AlertNotifier>();
        return services;
    }

    public static IEndpointRouteBuilder MapAlertingEndpoints(this IEndpointRouteBuilder routes)
    {
        AlertEndpoints.Map(routes);
        return routes;
    }
}
