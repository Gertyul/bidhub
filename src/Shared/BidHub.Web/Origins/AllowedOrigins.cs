using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace BidHub.Web.Origins;

public sealed class AllowedOriginsOptions
{
    public const string SectionName = "Cors";

    public string[] AllowedOrigins { get; init; } = [];
}

public static class AllowedOriginsExtensions
{
    private static readonly TimeSpan PreflightLifetime = TimeSpan.FromMinutes(10);

    public static IServiceCollection AddAllowedOrigins(this IServiceCollection services)
    {
        services.AddSingleton<IValidateOptions<AllowedOriginsOptions>, AllowedOriginsValidator>();
        services.AddOptions<AllowedOriginsOptions>()
            .BindConfiguration(AllowedOriginsOptions.SectionName)
            .ValidateOnStart();
        services.AddCors();
        services.AddOptions<CorsOptions>().Configure<IOptions<AllowedOriginsOptions>>((cors, origins) =>
            cors.AddDefaultPolicy(policy => policy
                .WithOrigins(origins.Value.AllowedOrigins)
                .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE")
                .WithHeaders(HeaderNames.Authorization, HeaderNames.ContentType)
                .WithExposedHeaders(HeaderNames.RetryAfter)
                .AllowCredentials()
                .SetPreflightMaxAge(PreflightLifetime)));

        return services;
    }
}

internal sealed class AllowedOriginsValidator(IHostEnvironment environment) : IValidateOptions<AllowedOriginsOptions>
{
    public ValidateOptionsResult Validate(string? name, AllowedOriginsOptions options)
    {
        var invalid = options.AllowedOrigins.Where(origin => !IsValid(origin)).ToArray();

        return invalid.Length == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"Cors:AllowedOrigins must contain exact origins such as https://bidhub.example, with HTTPS outside Development. Invalid: {string.Join(", ", invalid)}.");
    }

    private bool IsValid(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && environment.IsDevelopment()))
        && uri.UserInfo.Length == 0
        && origin.All(char.IsAscii)
        && !uri.Host.Contains('*')
        && string.Equals(uri.GetLeftPart(UriPartial.Authority), origin, StringComparison.Ordinal);
}
