namespace BidHub.Web.RateLimiting;

public interface IRateLimiter
{
    ValueTask<RateLimitDecision> AcquireAsync(string name, RateLimitRule rule, string partition);
}

internal sealed class RateLimiter(RedisRateLimiter redis, LocalRateLimiter local) : IRateLimiter
{
    public async ValueTask<RateLimitDecision> AcquireAsync(string name, RateLimitRule rule, string partition) =>
        await redis.TryAcquireAsync(name, rule, partition) ?? local.Acquire(name, rule, partition);
}
