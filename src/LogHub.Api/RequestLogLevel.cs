using Serilog.Events;

namespace LogHub.Api;

internal static class RequestLogLevel
{
    /// <summary>Request nhận log rất nhiều, ghi ở mức Debug để log của LogHub không bị ngập; lỗi vẫn là Error.</summary>
    public static LogEventLevel ForRequest(HttpContext ctx, double elapsedMs, Exception? ex)
    {
        if (ex is not null || ctx.Response.StatusCode >= 500)
            return LogEventLevel.Error;
        if (ctx.Request.Path.StartsWithSegments("/api/v1/logs") && HttpMethods.IsPost(ctx.Request.Method))
            return LogEventLevel.Debug;
        if (ctx.Request.Path.StartsWithSegments("/health"))
            return LogEventLevel.Verbose;
        return LogEventLevel.Information;
    }
}
