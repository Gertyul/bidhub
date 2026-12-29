using BidHub.Web.Origins;
using BidHub.Web.RateLimiting;
using BidHub.Web.Validation;
using Microsoft.Extensions.Options;

namespace BidHub.Api.Protection;

internal static class ApiProtection
{
    private static readonly TimeSpan HstsLifetime = TimeSpan.FromDays(365);

    public static IHostApplicationBuilder AddApiProtection(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;

        services.AddRequestValidation();
        services.AddAllowedOrigins();
        services.AddRateLimits();

        services.AddSingleton<IValidateOptions<ReverseProxyOptions>, ReverseProxyOptionsValidator>();
        services.AddOptions<ReverseProxyOptions>()
            .BindConfiguration(ReverseProxyOptions.SectionName)
            .ValidateOnStart();
        services.ConfigureOptions<ConfigureForwardedHeaders>();

        services.AddOptions<RequestLimitsOptions>()
            .BindConfiguration(RequestLimitsOptions.SectionName)
            .Validate(options => options.MaxBodyBytes > 0, "RequestLimits:MaxBodyBytes must be positive.")
            .ValidateOnStart();
        services.ConfigureOptions<ConfigureKestrel>();

        services.AddHsts(options => options.MaxAge = HstsLifetime);

        return builder;
    }

    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers.XContentTypeOptions = "nosniff";
                headers.XFrameOptions = "DENY";
                headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
                headers["Referrer-Policy"] = "no-referrer";
                headers.TryAdd("Cross-Origin-Resource-Policy", "same-origin");

                return Task.CompletedTask;
            });

            return next(context);
        });
}
