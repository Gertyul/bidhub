using System.Net;
using BidHub.IntegrationTests.Identity;
using StackExchange.Redis;
using Xunit;

namespace BidHub.IntegrationTests.Protection;

public sealed class RateLimitTests(IdentityDatabaseFixture database, RedisFixture redis)
{
    private const string ApiLimit = "RateLimiting:ApiPerClientIp";

    [Fact]
    public async Task Registration_is_limited_per_client_ip()
    {
        await using var api = ProtectionApi.Create(
            database, redis.ConnectionString, ProtectionApi.Limit("Identity:RateLimits:RegistrationPerClientIp", 2));
        using var client = api.CreateApiClient();
        await api.WaitForSharedLimitsAsync();
        var ip = ProtectionApi.NewIp();

        Assert.Equal(HttpStatusCode.Created, await RegisterAsync(client, ip).GetStatusAsync());
        Assert.Equal(HttpStatusCode.Created, await RegisterAsync(client, ip).GetStatusAsync());
        using var denied = await RegisterAsync(client, ip);

        await denied.AssertProblemAsync(HttpStatusCode.TooManyRequests, "rate_limited");
        Assert.InRange(denied.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromMinutes(29), TimeSpan.FromMinutes(30));
        Assert.Equal(HttpStatusCode.Created, await RegisterAsync(client, ProtectionApi.NewIp()).GetStatusAsync());
    }

    [Fact]
    public async Task Request_succeeds_after_the_retry_delay()
    {
        await using var api = ProtectionApi.Create(
            database, redis.ConnectionString, ProtectionApi.Limit("Identity:RateLimits:LoginPerClientIp", 1, "00:00:02"));
        using var client = api.CreateApiClient();
        await api.WaitForSharedLimitsAsync();
        var email = await api.CreateUserAsync();
        var ip = ProtectionApi.NewIp();

        Assert.Equal(HttpStatusCode.OK, await client.LoginFromAsync(ip, email).GetStatusAsync());
        using var denied = await client.LoginFromAsync(ip, email);
        Assert.Equal(HttpStatusCode.TooManyRequests, denied.StatusCode);

        await Task.Delay(denied.Headers.RetryAfter!.Delta!.Value, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, await client.LoginFromAsync(ip, email).GetStatusAsync());
    }

    [Fact]
    public async Task Simultaneous_requests_to_two_instances_share_one_limit()
    {
        await using var first = ProtectionApi.Create(database, redis.ConnectionString, ProtectionApi.Limit(ApiLimit, 5));
        await using var second = ProtectionApi.Create(database, redis.ConnectionString, ProtectionApi.Limit(ApiLimit, 5));
        using var firstClient = first.CreateApiClient();
        using var secondClient = second.CreateApiClient();
        await first.WaitForSharedLimitsAsync();
        await second.WaitForSharedLimitsAsync();
        var ip = ProtectionApi.NewIp();

        var statuses = await Task.WhenAll(Enumerable.Range(0, 40).Select(index =>
            Task.Run(() => (index % 2 == 0 ? firstClient : secondClient).GetMeAsync(ip).GetStatusAsync())));

        Assert.Equal(5, statuses.Count(status => status == HttpStatusCode.Unauthorized));
        Assert.Equal(35, statuses.Count(status => status == HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task Limit_reached_on_one_instance_applies_to_another()
    {
        await using var first = ProtectionApi.Create(database, redis.ConnectionString, ProtectionApi.Limit(ApiLimit, 1));
        await using var second = ProtectionApi.Create(database, redis.ConnectionString, ProtectionApi.Limit(ApiLimit, 1));
        using var firstClient = first.CreateApiClient();
        using var secondClient = second.CreateApiClient();
        await first.WaitForSharedLimitsAsync();
        await second.WaitForSharedLimitsAsync();
        var ip = ProtectionApi.NewIp();

        Assert.Equal(HttpStatusCode.Unauthorized, await firstClient.GetMeAsync(ip).GetStatusAsync());

        await secondClient.GetMeAsync(ip).AssertRateLimitedAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Requests_without_a_known_ip_share_one_limit(bool useRedis)
    {
        await using var api = ProtectionApi.Create(
            database,
            useRedis ? redis.ConnectionString : ProtectionApi.UnavailableRedis,
            ProtectionApi.Limit(ApiLimit, 2));
        using var client = api.CreateApiClient();

        if (useRedis)
        {
            await api.WaitForSharedLimitsAsync();
        }

        await client.GetMeAsync(ip: null).GetStatusAsync();
        await client.GetMeAsync(ip: null).GetStatusAsync();

        await client.GetMeAsync(ip: null).AssertRateLimitedAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, await client.GetMeAsync(ProtectionApi.NewIp()).GetStatusAsync());
    }

    [Theory]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:3::1", "2001:db8:1:4::1", false)]
    [InlineData("::ffff:192.0.2.7", "192.0.2.7", true)]
    public async Task Addresses_of_one_client_share_a_limit(string first, string second, bool isShared)
    {
        await using var api = ProtectionApi.Create(
            database, ProtectionApi.UnavailableRedis, ProtectionApi.Limit(ApiLimit, 1));
        using var client = api.CreateApiClient();

        await client.GetMeAsync(first).GetStatusAsync();

        Assert.Equal(
            isShared ? HttpStatusCode.TooManyRequests : HttpStatusCode.Unauthorized,
            await client.GetMeAsync(second).GetStatusAsync());
    }

    [Fact]
    public async Task Health_checks_are_not_limited()
    {
        await using var api = ProtectionApi.Create(
            database, ProtectionApi.UnavailableRedis, ProtectionApi.Limit(ApiLimit, 1));
        using var client = api.CreateApiClient();
        var ip = ProtectionApi.NewIp();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            Assert.Equal(HttpStatusCode.OK, await client.SendAsync(HttpMethod.Get, "/health/live", ip).GetStatusAsync());
        }
    }

    [Fact]
    public async Task Every_redis_key_expires_and_none_contains_the_email()
    {
        await using var api = ProtectionApi.Create(database, redis.ConnectionString);
        using var client = api.CreateApiClient();
        await api.WaitForSharedLimitsAsync();
        var email = await api.CreateUserAsync();
        var ip = ProtectionApi.NewIp();
        using var login = await client.LoginFromAsync(ip, email);
        await client.LoginFromAsync(ip, email, deviceToken: login.ReadDeviceToken()).GetStatusAsync();

        await using var connection = await ConnectionMultiplexer.ConnectAsync(redis.ConnectionString);
        var keys = await connection.GetServers().Single()
            .KeysAsync(pattern: "*")
            .ToArrayAsync(TestContext.Current.CancellationToken);
        var names = keys.Select(key => key.ToString()).ToArray();

        foreach (var name in new[] { "api", "login-ip", "login-ip-account", "login-account", "login-device" })
        {
            Assert.Contains(names, key => key.StartsWith($"bidhub:ratelimit:{name}:", StringComparison.Ordinal));
        }

        Assert.DoesNotContain(names, key => key.Contains('@') || key.Contains(email[..32], StringComparison.OrdinalIgnoreCase));

        foreach (var key in keys)
        {
            Assert.NotEqual(-1, (long)await connection.GetDatabase().ExecuteAsync("PTTL", key));
        }
    }

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string ip) =>
        client.SendAsync(
            HttpMethod.Post,
            "/api/auth/register",
            ip,
            new { email = IdentityApi.NewEmail(), password = IdentityApi.Password, displayName = "Test User" });
}
