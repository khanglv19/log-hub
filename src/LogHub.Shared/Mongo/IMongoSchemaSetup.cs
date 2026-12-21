using MongoDB.Driver;

namespace LogHub.Shared.Mongo;

/// <summary>
/// Mỗi module tự khai báo collection và index của mình. Lúc khởi động, host chạy lần lượt các setup này.
/// Mọi thao tác phải idempotent (chạy lại nhiều lần không lỗi).
/// </summary>
public interface IMongoSchemaSetup
{
    Task EnsureAsync(IMongoDatabase database, CancellationToken cancellationToken);
}
