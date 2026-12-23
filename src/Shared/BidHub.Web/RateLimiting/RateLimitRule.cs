namespace BidHub.Web.RateLimiting;

public sealed record RateLimitRule(int Limit, TimeSpan Period)
{
    private static readonly TimeSpan MinimumInterval = TimeSpan.FromMilliseconds(1);
    private static readonly TimeSpan MaximumPeriod = TimeSpan.FromDays(1);

    public bool IsValid => Limit > 0 && Period > TimeSpan.Zero && Period <= MaximumPeriod && Interval >= MinimumInterval;

    internal TimeSpan Interval => Period / Limit;

    public bool IsLooserThan(RateLimitRule other) => Limit > other.Limit && Interval < other.Interval;
}

public readonly record struct RateLimitDecision(bool IsAllowed, TimeSpan RetryAfter)
{
    public static readonly RateLimitDecision Allowed = new(true, TimeSpan.Zero);

    public static RateLimitDecision Denied(TimeSpan retryAfter) => new(false, retryAfter);
}
