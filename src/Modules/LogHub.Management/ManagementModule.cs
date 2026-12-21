using LogHub.Management.Apps;
using LogHub.Management.Auth;
using LogHub.Management.Infrastructure;
using LogHub.Management.Users;
using LogHub.Shared.Contracts;
using LogHub.Shared.Mongo;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LogHub.Management;

/// <summary>Module Management: ứng dụng, API key, người dùng, đăng nhập.</summary>
public static class ManagementModule
{
    public const string LoginRateLimitPolicy = AuthEndpoints.LoginRateLimitPolicy;

    public static IServiceCollection AddManagementModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.Section));
        services.Configure<SeedOptions>(configuration.GetSection(SeedOptions.Section));
        services.AddMemoryCache();

        services.AddSingleton<IMongoSchemaSetup, ManagementSchemaSetup>();
        services.AddSingleton<ApiKeyValidator>();
        services.AddSingleton<IApiKeyValidator>(sp => sp.GetRequiredService<ApiKeyValidator>());
        services.AddSingleton<AppService>();

        services.AddSingleton<IPasswordHasher<UserDocument>, PasswordHasher<UserDocument>>();
        services.AddSingleton<TokenService>();
        services.AddSingleton<AuthService>();
        services.AddSingleton<UserService>();
        services.AddHostedService<AdminSeeder>();
        return services;
    }

    /// <summary>Khóa ký JWT dùng chung cho phát hành (TokenService) và kiểm tra token (JwtBearer ở host).</summary>
    public static Microsoft.IdentityModel.Tokens.SecurityKey CreateSigningKey(string key) => TokenService.CreateSigningKey(key);

    public static IEndpointRouteBuilder MapManagementEndpoints(this IEndpointRouteBuilder routes)
    {
        AuthEndpoints.Map(routes);
        AppEndpoints.Map(routes);
        UserEndpoints.Map(routes);
        return routes;
    }
}
