namespace BidHub.Web.RateLimiting;

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public RateLimitRule ApiPerClientIp { get; init; } = new(300, TimeSpan.FromMinutes(1));

    public TimeSpan RedisTimeout { get; init; } = TimeSpan.FromMilliseconds(250);

    public TimeSpan RedisRetryDelay { get; init; } = TimeSpan.FromSeconds(5);
}
