using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace BidHub.Web.RateLimiting;

internal sealed partial class RedisRateLimiter(
    IServiceProvider services,
    IOptions<RateLimitingOptions> options,
    ILogger<RedisRateLimiter> logger)
{
    private const long NoRetryScheduled = 0;

    private const string Script = """
        local interval = tonumber(ARGV[1])
        local limit = tonumber(ARGV[2])
        local time = redis.call('TIME')
        local now = tonumber(time[1]) * 1000000 + tonumber(time[2])
        local full_at = math.max(tonumber(redis.call('GET', KEYS[1]) or now), now) + interval
        local wait = full_at - interval * limit - now
        if wait > 0 then
          return math.ceil(wait)
        end
        redis.call('SET', KEYS[1], string.format('%.0f', full_at), 'PX', math.ceil((full_at - now) / 1000))
        return 0
        """;

    private readonly Task<IConnectionMultiplexer> _connection =
        Task.Run(services.GetRequiredService<IConnectionMultiplexer>);

    private long _retryAt = NoRetryScheduled;
    private int _isUnavailable;

    public async ValueTask<RateLimitDecision?> TryAcquireAsync(string name, RateLimitRule rule, string partition)
    {
        if (!_connection.IsCompletedSuccessfully || !_connection.Result.IsConnected)
        {
            ReportUnavailable(_connection.Exception?.InnerException);

            return null;
        }

        if (!CanCallRedis())
        {
            return null;
        }

        try
        {
            var result = await _connection.Result.GetDatabase()
                .ScriptEvaluateAsync(
                    Script,
                    [$"bidhub:ratelimit:{name}:{partition}"],
                    [(long)rule.Interval.TotalMicroseconds, rule.Limit])
                .WaitAsync(options.Value.RedisTimeout);
            var waitMicroseconds = (long)result;
            ReportAvailable();

            return waitMicroseconds == 0
                ? RateLimitDecision.Allowed
                : RateLimitDecision.Denied(TimeSpan.FromMicroseconds(waitMicroseconds));
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            Interlocked.Exchange(ref _retryAt, GetNextRetry());
            ReportUnavailable(exception);

            return null;
        }
    }

    private bool CanCallRedis()
    {
        var retryAt = Interlocked.Read(ref _retryAt);

        return retryAt == NoRetryScheduled
            || (Stopwatch.GetTimestamp() >= retryAt
                && Interlocked.CompareExchange(ref _retryAt, GetNextRetry(), retryAt) == retryAt);
    }

    private long GetNextRetry() =>
        Stopwatch.GetTimestamp() + (long)(options.Value.RedisRetryDelay.TotalSeconds * Stopwatch.Frequency);

    private void ReportAvailable()
    {
        Interlocked.Exchange(ref _retryAt, NoRetryScheduled);

        if (Interlocked.Exchange(ref _isUnavailable, 0) == 1)
        {
            LogAvailable(logger);
        }
    }

    private void ReportUnavailable(Exception? exception)
    {
        if (Interlocked.Exchange(ref _isUnavailable, 1) == 0)
        {
            LogUnavailable(logger, exception?.GetType().Name ?? "NotConnected");
        }
    }

    [LoggerMessage(LogLevel.Warning, "Redis is unavailable ({Reason}). Rate limits are counted by this instance only.")]
    private static partial void LogUnavailable(ILogger logger, string reason);

    [LoggerMessage(LogLevel.Information, "Redis is available. Rate limits are shared between instances again.")]
    private static partial void LogAvailable(ILogger logger);
}
