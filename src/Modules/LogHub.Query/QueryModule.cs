using LogHub.Query.Api;
using LogHub.Query.Application;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LogHub.Query;

/// <summary>Module Query: tìm kiếm, xem chi tiết, thống kê tổng quan và live tail.</summary>
public static class QueryModule
{
    public static IServiceCollection AddQueryModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<LiveTailOptions>(configuration.GetSection(LiveTailOptions.Section));
        services.AddSingleton<LogQueryService>();
        services.AddSingleton<StatsService>();
        services.AddSingleton<LiveTailService>();
        return services;
    }

    public static IEndpointRouteBuilder MapQueryEndpoints(this IEndpointRouteBuilder routes)
    {
        LogQueryEndpoints.Map(routes);
        return routes;
    }
}
