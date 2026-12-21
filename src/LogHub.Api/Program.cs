using System.Security.Cryptography;
using System.Threading.RateLimiting;
using LogHub.Alerting;
using LogHub.Api;
using LogHub.Ingestion;
using LogHub.Management;
using LogHub.Management.Auth;
using LogHub.Query;
using LogHub.Shared.Contracts;
using LogHub.Shared.Mongo;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using MongoDB.Bson;
using MongoDB.Driver;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// LogHub tự ghi log của chính nó ra console và file, KHÔNG gửi vào chính nó (tránh vòng lặp khi lỗi).
builder.Services.AddSerilog((services, config) => config
    .ReadFrom.Configuration(builder.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext());

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.Configure<MongoOptions>(builder.Configuration.GetSection(MongoOptions.Section));
builder.Services.AddLogHubMongo();

// Bốn module của Modular Monolith.
builder.Services.AddManagementModule(builder.Configuration);
builder.Services.AddIngestionModule(builder.Configuration);
builder.Services.AddQueryModule(builder.Configuration);
builder.Services.AddAlertingModule(builder.Configuration);

// ---- Xác thực người dùng dashboard bằng JWT ----
var jwt = builder.Configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
if (string.IsNullOrWhiteSpace(jwt.SigningKey))
{
    if (!builder.Environment.IsDevelopment())
        throw new InvalidOperationException("Thiếu Jwt:SigningKey (đặt biến môi trường Jwt__SigningKey, tối thiểu 32 ký tự).");
    // Môi trường dev: tự sinh khóa ngẫu nhiên mỗi lần chạy (khởi động lại thì phải đăng nhập lại).
    jwt.SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    builder.Configuration[$"{JwtOptions.Section}:SigningKey"] = jwt.SigningKey;
}
if (jwt.SigningKey.Length < 32)
    throw new InvalidOperationException("Jwt:SigningKey phải dài ít nhất 32 ký tự.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = ManagementModule.CreateSigningKey(jwt.SigningKey),
            NameClaimType = "unique_name",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthPolicies.Viewer, p => p.RequireRole(Roles.Admin, Roles.Viewer))
    .AddPolicy(AuthPolicies.Admin, p => p.RequireRole(Roles.Admin));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Chống dò mật khẩu: tối đa 10 lần đăng nhập mỗi phút cho mỗi địa chỉ IP.
    options.AddPolicy(ManagementModule.LoginRateLimitPolicy, http =>
        RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var corsOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi(o => o.AddDocumentTransformer<OpenApiInfoTransformer>());

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSerilogRequestLogging(o => o.GetLevel = RequestLogLevel.ForRequest);
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(o => o.WithTitle("LogHub API"));
}

app.MapGet("/health", async (IMongoDatabase db, CancellationToken ct) =>
{
    try
    {
        await db.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1), cancellationToken: ct);
        return Results.Ok(new { status = "healthy", mongo = "ok" });
    }
    catch (Exception ex)
    {
        return Results.Json(new { status = "unhealthy", mongo = ex.Message }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
}).AllowAnonymous().ExcludeFromDescription();

app.MapManagementEndpoints();
app.MapIngestionEndpoints();
app.MapQueryEndpoints();
app.MapAlertingEndpoints();

app.Run();

public partial class Program;
