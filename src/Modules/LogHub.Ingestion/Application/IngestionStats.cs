namespace LogHub.Ingestion.Application;

/// <summary>Bộ đếm đơn giản cho màn hình trạng thái và test.</summary>
public sealed class IngestionStats
{
    private long _accepted, _rejected, _throttled, _written, _failed, _lastFlushTicks;

    public long Accepted => Interlocked.Read(ref _accepted);
    public long Rejected => Interlocked.Read(ref _rejected);
    public long Throttled => Interlocked.Read(ref _throttled);
    public long Written => Interlocked.Read(ref _written);
    public long Failed => Interlocked.Read(ref _failed);

    public DateTime? LastFlushAt
    {
        get
        {
            var ticks = Interlocked.Read(ref _lastFlushTicks);
            return ticks == 0 ? null : new DateTime(ticks, DateTimeKind.Utc);
        }
    }

    internal void AddAccepted(int n) => Interlocked.Add(ref _accepted, n);
    internal void AddRejected(int n) => Interlocked.Add(ref _rejected, n);
    internal void AddThrottled(int n) => Interlocked.Add(ref _throttled, n);
    internal void AddWritten(int n, DateTime at)
    {
        Interlocked.Add(ref _written, n);
        Interlocked.Exchange(ref _lastFlushTicks, at.Ticks);
    }
    internal void AddFailed(int n) => Interlocked.Add(ref _failed, n);
}

public sealed record IngestionStatusDto(
    int QueueDepth,
    int QueueCapacity,
    long Accepted,
    long Rejected,
    long Throttled,
    long Written,
    long Failed,
    DateTime? LastFlushAt);
