using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace BidHub.Web.RateLimiting;

public static class RateLimitingExtensions
{
    public static IServiceCollection AddRateLimits(this IServiceCollection services)
    {
        services.AddOptions<RateLimitingOptions>()
            .BindConfiguration(RateLimitingOptions.SectionName)
            .Validate(
                options => options.ApiPerClientIp.IsValid,
                "RateLimiting:ApiPerClientIp must have a positive limit and a period of at most one day.")
            .Validate(
                options => options.RedisTimeout > TimeSpan.Zero && options.RedisTimeout <= TimeSpan.FromSeconds(5),
                "RateLimiting:RedisTimeout must be positive and at most 5 seconds.")
            .Validate(
                options => options.RedisRetryDelay > TimeSpan.Zero && options.RedisRetryDelay <= TimeSpan.FromMinutes(5),
                "RateLimiting:RedisRetryDelay must be positive and at most 5 minutes.")
            .ValidateOnStart();
        services.AddSingleton<RedisRateLimiter>();
        services.AddSingleton<LocalRateLimiter>();
        services.AddSingleton<IRateLimiter, RateLimiter>();

        return services;
    }

    public static IApplicationBuilder UseClientIpRateLimits(this IApplicationBuilder app) =>
        app.UseMiddleware<ClientIpRateLimitMiddleware>();

    public static TBuilder LimitByClientIp<TBuilder>(
        this TBuilder endpoints,
        string name,
        Func<IServiceProvider, RateLimitRule> getRule,
        bool replacesApiLimit = false)
        where TBuilder : IEndpointConventionBuilder =>
        endpoints.WithMetadata(new ClientIpRateLimit(name, getRule, replacesApiLimit));
}
