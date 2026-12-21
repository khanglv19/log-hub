using LogHub.Query.Api;
using LogHub.Query.Application;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LogHub.Query;

/// <summary>Module Query: tìm kiếm và xem chi tiết log (giai đoạn 2 thêm thống kê, live tail).</summary>
public static class QueryModule
{
    public static IServiceCollection AddQueryModule(this IServiceCollection services)
    {
        services.AddSingleton<LogQueryService>();
        return services;
    }

    public static IEndpointRouteBuilder MapQueryEndpoints(this IEndpointRouteBuilder routes)
    {
        LogQueryEndpoints.Map(routes);
        return routes;
    }
}
