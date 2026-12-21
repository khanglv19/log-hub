using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace LogHub.Api;

internal sealed class OpenApiInfoTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info = new OpenApiInfo
        {
            Title = "LogHub API",
            Version = "v1",
            Description = "Hệ thống log tập trung: nhận log (X-Api-Key), tìm kiếm và quản lý (JWT).",
        };
        return Task.CompletedTask;
    }
}
