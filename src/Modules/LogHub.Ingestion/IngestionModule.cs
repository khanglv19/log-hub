using LogHub.Ingestion.Api;
using LogHub.Ingestion.Application;
using LogHub.Ingestion.Infrastructure;
using LogHub.Shared.Mongo;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LogHub.Ingestion;

/// <summary>Module Ingestion: nhận log qua HTTP, đưa vào hàng đợi, ghi MongoDB theo lô.</summary>
public static class IngestionModule
{
    public static IServiceCollection AddIngestionModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<IngestionOptions>(configuration.GetSection(IngestionOptions.Section));
        services.AddSingleton<IMongoSchemaSetup, IngestionSchemaSetup>();
        services.AddSingleton(sp => new LogNormalizer(sp.GetRequiredService<IOptions<IngestionOptions>>().Value));
        services.AddSingleton<IngestionQueue>();
        services.AddSingleton<IngestionStats>();
        services.AddSingleton<IngestRateLimiter>();
        services.AddHostedService<LogBatchWriter>();
        return services;
    }

    public static IEndpointRouteBuilder MapIngestionEndpoints(this IEndpointRouteBuilder routes)
    {
        var options = routes.ServiceProvider.GetRequiredService<IOptions<IngestionOptions>>().Value;
        IngestEndpoints.Map(routes, options);
        return routes;
    }
}
