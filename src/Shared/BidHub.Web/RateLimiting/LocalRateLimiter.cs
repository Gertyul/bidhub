using System.Threading.RateLimiting;

namespace BidHub.Web.RateLimiting;

internal sealed class LocalRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<Request> _limiter = PartitionedRateLimiter.Create<Request, Request>(
        request => RateLimitPartition.GetTokenBucketLimiter(request, _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = request.Rule.Limit,
            TokensPerPeriod = 1,
            ReplenishmentPeriod = request.Rule.Interval,
            QueueLimit = 0,
        }));

    public RateLimitDecision Acquire(string name, RateLimitRule rule, string partition)
    {
        using var lease = _limiter.AttemptAcquire(new Request(name, rule, partition));

        if (lease.IsAcquired)
        {
            return RateLimitDecision.Allowed;
        }

        return RateLimitDecision.Denied(
            lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter) ? retryAfter : rule.Interval);
    }

    public void Dispose() => _limiter.Dispose();

    private sealed record Request(string Name, RateLimitRule Rule, string Partition);
}
