using LogHub.Ingestion.Application;
using LogHub.Shared.Logs;
using Microsoft.Extensions.Options;

namespace LogHub.UnitTests.Ingestion;

public class IngestionQueueTests
{
    private static List<LogDocument> Logs(int n) => Enumerable.Range(0, n).Select(_ => new LogDocument()).ToList();

    [Fact]
    public void Whole_batch_is_rejected_when_it_does_not_fit()
    {
        var queue = new IngestionQueue(Options.Create(new IngestionOptions { QueueCapacity = 10 }));

        Assert.True(queue.TryEnqueue(Logs(8)));
        Assert.False(queue.TryEnqueue(Logs(3)));
        Assert.Equal(8, queue.Pending);
        Assert.True(queue.TryEnqueue(Logs(2)));
        Assert.Equal(10, queue.Pending);
    }

    [Fact]
    public void Rate_limiter_counts_logs_not_requests()
    {
        using var limiter = new IngestRateLimiter(Options.Create(new IngestionOptions
        {
            LogsPerSecondPerKey = 100, BurstPerKey = 1000, MaxEventsPerRequest = 1000,
        }));

        using (var first = limiter.Acquire("k1", 1000)) Assert.True(first.IsAcquired);
        using (var second = limiter.Acquire("k1", 1)) Assert.False(second.IsAcquired);
        using (var other = limiter.Acquire("k2", 500)) Assert.True(other.IsAcquired);
    }
}
