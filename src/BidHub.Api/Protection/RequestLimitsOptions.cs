using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Options;

namespace BidHub.Api.Protection;

internal sealed class RequestLimitsOptions
{
    public const string SectionName = "RequestLimits";

    public long MaxBodyBytes { get; init; } = 64 * 1024;
}

internal sealed class ConfigureKestrel(IOptions<RequestLimitsOptions> limits) : IConfigureOptions<KestrelServerOptions>
{
    public void Configure(KestrelServerOptions options)
    {
        options.AddServerHeader = false;
        options.Limits.MaxRequestBodySize = limits.Value.MaxBodyBytes;
    }
}
