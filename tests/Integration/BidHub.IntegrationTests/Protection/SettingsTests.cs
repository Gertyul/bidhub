using BidHub.IntegrationTests.Identity;
using Microsoft.Extensions.Options;
using Xunit;

namespace BidHub.IntegrationTests.Protection;

public sealed class SettingsTests(IdentityDatabaseFixture database)
{
    [Theory]
    [InlineData("Identity:DeviceKey", "")]
    [InlineData("Identity:DeviceKey", "31-bytes-long-key-is-too-short!")]
    [InlineData("Identity:DeviceKey", "local-development-only-signing-key")]
    [InlineData("Identity:RateLimits:LoginPerClientIp:Limit", "0", "Identity:RateLimits:LoginPerClientIp")]
    [InlineData("Identity:RateLimits:LoginPerDevice:Period", "00:00:00", "Identity:RateLimits:LoginPerDevice")]
    [InlineData("Identity:RateLimits:LoginPerAccount:Limit", "5", "Identity:RateLimits:LoginPerAccount")]
    [InlineData("Identity:PasswordHashing:MaxConcurrency", "0")]
    [InlineData("Identity:PasswordHashing:QueueLimit", "-1")]
    [InlineData("Catalog:MongoDatabase", "")]
    [InlineData("Catalog:RateLimits:SearchPerClientIp:Limit", "0", "Catalog:RateLimits:SearchPerClientIp")]
    [InlineData("Catalog:RateLimits:LotCreationPerSeller:Limit", "0", "Catalog:RateLimits:LotCreationPerSeller")]
    [InlineData("Catalog:DecisionDelivery:Timeout", "00:00:00")]
    [InlineData("Catalog:DecisionDelivery:MaximumRetryDelay", "00:00:01")]
    [InlineData("Catalog:Photos:StoragePath", "")]
    [InlineData("Catalog:Photos:PublicBaseUrl", "photos.bidhub.example")]
    [InlineData("Catalog:Photos:MaximumProcessing", "0")]
    [InlineData("Catalog:Photos:MaximumSide", "499")]
    [InlineData("Catalog:Photos:MinimumBytesPerSecond", "0")]
    [InlineData("Catalog:Photos:CheckDelay", "00:00:15")]
    [InlineData("Catalog:Photos:IncomingRetention", "00:05:00")]
    [InlineData("RateLimiting:ApiPerClientIp:Limit", "-1", "RateLimiting:ApiPerClientIp")]
    [InlineData("RateLimiting:RedisTimeout", "00:00:00")]
    [InlineData("RateLimiting:RedisRetryDelay", "00:00:00")]
    [InlineData("RequestLimits:MaxBodyBytes", "0")]
    [InlineData("Cors:AllowedOrigins:0", "*", "Cors:AllowedOrigins")]
    [InlineData("Cors:AllowedOrigins:0", "https://*.bidhub.example", "Cors:AllowedOrigins")]
    [InlineData("Cors:AllowedOrigins:0", "https://bidhub.example/", "Cors:AllowedOrigins")]
    [InlineData("Cors:AllowedOrigins:0", "https://bidhub.example/path", "Cors:AllowedOrigins")]
    [InlineData("ReverseProxy:TrustedNetworks:0", "proxy", "ReverseProxy:TrustedNetworks")]
    [InlineData("ReverseProxy:TrustedNetworks:0", "0.0.0.0/0", "ReverseProxy:TrustedNetworks")]
    [InlineData("ReverseProxy:TrustedNetworks:0", "::/0", "ReverseProxy:TrustedNetworks")]
    [InlineData("ReverseProxy:ForwardLimit", "0")]
    [InlineData("FORWARDEDHEADERS_ENABLED", "true")]
    public async Task Invalid_setting_prevents_startup(string key, string value, string? reportedAs = null)
    {
        await using var api = new IdentityApi(
            database.ConnectionString,
            settings: new Dictionary<string, string> { [key] = value });

        var exception = Assert.Throws<OptionsValidationException>(() => api.CreateApiClient());

        Assert.Contains(reportedAs ?? key, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Http_origin_prevents_startup_in_production()
    {
        await using var api = new IdentityApi(
            database.ConnectionString,
            "Production",
            new Dictionary<string, string>
            {
                ["Identity:SigningKey"] = new('s', 32),
                ["Identity:DeviceKey"] = new('d', 32),
                ["Cors:AllowedOrigins:0"] = "http://bidhub.example",
            });

        var exception = Assert.Throws<OptionsValidationException>(() => api.CreateApiClient());

        Assert.Contains("Cors:AllowedOrigins", exception.Message, StringComparison.Ordinal);
    }
}
