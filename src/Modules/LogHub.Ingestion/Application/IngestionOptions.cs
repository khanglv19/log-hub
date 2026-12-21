namespace LogHub.Ingestion.Application;

public sealed class IngestionOptions
{
    public const string Section = "Ingestion";

    /// <summary>Số log tối đa nằm chờ trong hàng đợi. Đầy thì API trả 429.</summary>
    public int QueueCapacity { get; set; } = 100_000;

    public int BatchSize { get; set; } = 1_000;

    public TimeSpan FlushInterval { get; set; } = TimeSpan.FromSeconds(1);

    public int MaxEventsPerRequest { get; set; } = 1_000;

    public long MaxRequestBytes { get; set; } = 1_048_576;

    /// <summary>Tốc độ trung bình cho phép mỗi API key (log/giây).</summary>
    public int LogsPerSecondPerKey { get; set; } = 5_000;

    /// <summary>Số log được gửi dồn một lúc trước khi bị giới hạn.</summary>
    public int BurstPerKey { get; set; } = 10_000;

    public int MaxMessageLength { get; set; } = 32 * 1024;

    public int MaxExceptionLength { get; set; } = 64 * 1024;

    public int MaxPropertyStringLength { get; set; } = 4 * 1024;

    /// <summary>Lô ghi lỗi sau 3 lần thử được lưu ra đây và tự nạp lại khi khởi động.</summary>
    public string FailedBatchDirectory { get; set; } = "failed-batches";
}
