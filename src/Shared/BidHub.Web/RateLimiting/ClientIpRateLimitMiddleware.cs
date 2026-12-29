using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace BidHub.Web.RateLimiting;

internal sealed record ClientIpRateLimit(
    string Name,
    Func<IServiceProvider, RateLimitRule> GetRule,
    bool ReplacesApiLimit = false);

internal sealed class ClientIpRateLimitMiddleware(
    RequestDelegate next,
    IRateLimiter limiter,
    IOptions<RateLimitingOptions> options)
{
    private readonly ClientIpRateLimit _apiLimit = new("api", _ => options.Value.ApiPerClientIp);

    public async Task InvokeAsync(HttpContext context)
    {
        foreach (var limit in GetLimits(context))
        {
            var decision = await limiter.AcquireAsync(
                limit.Name,
                limit.GetRule(context.RequestServices),
                ClientIp.GetPartition(context));

            if (!decision.IsAllowed)
            {
                await RetryableProblem.RateLimited(decision.RetryAfter).ExecuteAsync(context);

                return;
            }
        }

        await next(context);
    }

    private IEnumerable<ClientIpRateLimit> GetLimits(HttpContext context)
    {
        var endpointLimits = context.GetEndpoint()?.Metadata.GetOrderedMetadata<ClientIpRateLimit>() ?? [];

        return context.Request.Path.StartsWithSegments(ApiRoutes.Prefix)
            && !endpointLimits.Any(limit => limit.ReplacesApiLimit)
            ? endpointLimits.Prepend(_apiLimit)
            : endpointLimits;
    }
}
