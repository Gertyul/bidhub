using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using IPNetwork = System.Net.IPNetwork;

namespace BidHub.Api.Protection;

internal sealed class ReverseProxyOptions
{
    public const string SectionName = "ReverseProxy";

    public string[] TrustedNetworks { get; init; } = [];

    public int ForwardLimit { get; init; } = 1;
}

internal sealed class ReverseProxyOptionsValidator(IConfiguration configuration) : IValidateOptions<ReverseProxyOptions>
{
    private const string TrustEveryProxySwitch = "FORWARDEDHEADERS_ENABLED";

    public ValidateOptionsResult Validate(string? name, ReverseProxyOptions options)
    {
        if (string.Equals(configuration[TrustEveryProxySwitch], bool.TrueString, StringComparison.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Fail(
                $"ASPNETCORE_{TrustEveryProxySwitch} trusts every proxy. Use ReverseProxy:TrustedNetworks instead.");
        }

        if (options.ForwardLimit <= 0)
        {
            return ValidateOptionsResult.Fail("ReverseProxy:ForwardLimit must be positive.");
        }

        var invalid = options.TrustedNetworks
            .Where(network => !IPNetwork.TryParse(network, out var parsed) || parsed.PrefixLength == 0)
            .ToArray();

        return invalid.Length == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"ReverseProxy:TrustedNetworks must contain networks such as 10.0.0.0/24. Invalid: {string.Join(", ", invalid)}.");
    }
}

internal sealed class ConfigureForwardedHeaders(IOptions<ReverseProxyOptions> proxy)
    : IConfigureOptions<ForwardedHeadersOptions>
{
    public void Configure(ForwardedHeadersOptions options)
    {
        options.KnownProxies.Clear();
        options.KnownIPNetworks.Clear();
        options.ForwardLimit = proxy.Value.ForwardLimit;
        options.ForwardedHeaders = proxy.Value.TrustedNetworks.Length == 0
            ? ForwardedHeaders.None
            : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

        foreach (var network in proxy.Value.TrustedNetworks)
        {
            options.KnownIPNetworks.Add(IPNetwork.Parse(network));
        }
    }
}
