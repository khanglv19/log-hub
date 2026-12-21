using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace LogHub.Ingestion.Application;

/// <summary>
/// Giới hạn số log (không phải số request) mỗi API key bằng token bucket: mỗi log tốn một token,
/// bucket nạp LogsPerSecondPerKey token mỗi giây, chứa tối đa BurstPerKey token.
/// </summary>
public sealed class IngestRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter;

    public IngestRateLimiter(IOptions<IngestionOptions> options)
    {
        var o = options.Value;
        _limiter = PartitionedRateLimiter.Create<string, string>(keyId =>
            RateLimitPartition.GetTokenBucketLimiter(keyId, _ => new TokenBucketRateLimiterOptions
            {
                TokenLimit = Math.Max(o.BurstPerKey, o.MaxEventsPerRequest),
                TokensPerPeriod = o.LogsPerSecondPerKey,
                ReplenishmentPeriod = TimeSpan.FromSeconds(1),
                QueueLimit = 0,
                AutoReplenishment = true,
            }));
    }

    public RateLimitLease Acquire(string keyId, int logCount) => _limiter.AttemptAcquire(keyId, logCount);

    public void Dispose() => _limiter.Dispose();
}
