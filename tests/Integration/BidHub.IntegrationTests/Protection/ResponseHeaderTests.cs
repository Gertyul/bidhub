using System.Net;
using BidHub.Identity.Application;
using BidHub.IntegrationTests.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace BidHub.IntegrationTests.Protection;

public sealed class ResponseHeaderTests(IdentityDatabaseFixture database)
{
    [Theory]
    [InlineData("GET", "/health/live", HttpStatusCode.OK)]
    [InlineData("GET", "/missing", HttpStatusCode.NotFound)]
    [InlineData("POST", "/api/auth/login", HttpStatusCode.InternalServerError)]
    public async Task Every_response_has_security_headers(string method, string path, HttpStatusCode expected)
    {
        await using var api = ProtectionApi.Create(
            database,
            ProtectionApi.UnavailableRedis,
            configureServices: services => services.AddSingleton<IPasswordHasher, FailingPasswordHasher>());
        using var client = api.CreateApiClient();
        object? body = method == "POST" ? new { email = IdentityApi.NewEmail(), password = IdentityApi.Password } : null;

        using var response = await client.SendAsync(new HttpMethod(method), path, ProtectionApi.NewIp(), body);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("nosniff", GetHeader(response, HeaderNames.XContentTypeOptions));
        Assert.Equal("DENY", GetHeader(response, HeaderNames.XFrameOptions));
        Assert.Equal("no-referrer", GetHeader(response, "Referrer-Policy"));
        Assert.Equal("same-origin", GetHeader(response, "Cross-Origin-Resource-Policy"));
        Assert.Equal(
            "default-src 'none'; frame-ancestors 'none'",
            GetHeader(response, HeaderNames.ContentSecurityPolicy));
    }

    [Fact]
    public async Task Https_is_remembered_by_browsers_in_production()
    {
        await using var api = ProtectionApi.Create(
            database,
            ProtectionApi.UnavailableRedis,
            new Dictionary<string, string>
            {
                ["Identity:SigningKey"] = new('s', 32),
                ["Identity:DeviceKey"] = new('d', 32),
            },
            environment: "Production");
        using var client = api.CreateApiClient();
        client.BaseAddress = new Uri("https://api.bidhub.example");

        using var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        Assert.Equal("max-age=31536000", GetHeader(response, HeaderNames.StrictTransportSecurity));
    }

    [Theory]
    [InlineData(AuthRequests.AllowedOrigin, true)]
    [InlineData("https://evil.example", false)]
    [InlineData("http://localhost:5173.evil.example", false)]
    [InlineData("null", false)]
    public async Task Only_listed_origins_can_read_responses(string origin, bool isAllowed)
    {
        await using var api = ProtectionApi.Create(
            database,
            ProtectionApi.UnavailableRedis,
            ProtectionApi.Limit("RateLimiting:ApiPerClientIp", 1));
        using var client = api.CreateApiClient();
        var ip = ProtectionApi.NewIp();

        using var preflight = await client.SendAsync(
            HttpMethod.Options,
            "/api/auth/login",
            ip,
            headers:
            [
                (HeaderNames.Origin, origin),
                (HeaderNames.AccessControlRequestMethod, "POST"),
                (HeaderNames.AccessControlRequestHeaders, "content-type"),
            ]);
        using var response = await client.GetMeAsync(ip, (HeaderNames.Origin, origin));
        using var limited = await client.GetMeAsync(ip, (HeaderNames.Origin, origin));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);

        foreach (var current in new[] { preflight, response, limited })
        {
            Assert.Equal(isAllowed ? origin : null, GetHeader(current, HeaderNames.AccessControlAllowOrigin));
            Assert.Equal(isAllowed ? "true" : null, GetHeader(current, HeaderNames.AccessControlAllowCredentials));
        }

        Assert.Equal(isAllowed ? "Retry-After" : null, GetHeader(limited, HeaderNames.AccessControlExposeHeaders));
    }

    private static string? GetHeader(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values) : null;

    private sealed class FailingPasswordHasher : IPasswordHasher
    {
        public string DecoyHash => string.Empty;

        public string Hash(string password) => throw new NotSupportedException();

        public bool Verify(string password, string passwordHash) => throw new NotSupportedException();
    }
}
