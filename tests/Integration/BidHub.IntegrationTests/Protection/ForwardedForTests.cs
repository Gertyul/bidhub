using System.Net;
using BidHub.IntegrationTests.Identity;
using Xunit;

namespace BidHub.IntegrationTests.Protection;

public sealed class ForwardedForTests(IdentityDatabaseFixture database)
{
    private const string ProxyIp = "172.30.0.5";
    private const string TrustedNetwork = "172.30.0.0/24";

    [Theory]
    [InlineData(null, ProxyIp)]
    [InlineData(TrustedNetwork, "203.0.113.9")]
    public async Task Header_from_an_untrusted_address_is_ignored(string? trustedNetwork, string connectionIp)
    {
        await using var api = CreateApi(trustedNetwork);
        using var client = api.CreateApiClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(client, connectionIp, "198.51.100.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await GetAsync(client, connectionIp, "198.51.100.2"));
    }

    [Fact]
    public async Task Header_from_a_trusted_proxy_separates_clients()
    {
        await using var api = CreateApi(TrustedNetwork);
        using var client = api.CreateApiClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(client, ProxyIp, "198.51.100.1"));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(client, ProxyIp, "198.51.100.2"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await GetAsync(client, ProxyIp, "198.51.100.1"));
    }

    [Fact]
    public async Task Address_added_by_the_client_does_not_bypass_the_limit()
    {
        await using var api = CreateApi(TrustedNetwork);
        using var client = api.CreateApiClient();

        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync(client, ProxyIp, "192.0.2.1, 198.51.100.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await GetAsync(client, ProxyIp, "192.0.2.2, 198.51.100.1"));
    }

    private static Task<HttpStatusCode> GetAsync(HttpClient client, string connectionIp, string forwardedFor) =>
        client.GetMeAsync(connectionIp, ("X-Forwarded-For", forwardedFor)).GetStatusAsync();

    private IdentityApi CreateApi(string? trustedNetwork)
    {
        var settings = ProtectionApi.Limit("RateLimiting:ApiPerClientIp", 1);

        if (trustedNetwork is not null)
        {
            settings["ReverseProxy:TrustedNetworks:0"] = trustedNetwork;
        }

        return ProtectionApi.Create(database, ProtectionApi.UnavailableRedis, settings);
    }
}
