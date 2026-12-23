using System.Diagnostics;
using System.Net;
using BidHub.IntegrationTests.Identity;
using Testcontainers.Redis;
using Xunit;

namespace BidHub.IntegrationTests.Protection;

public sealed class RedisOutageTests(IdentityDatabaseFixture database) : IAsyncLifetime
{
    private readonly RedisContainer _redis = new RedisBuilder(StoresFixture.RedisImage).Build();

    public async ValueTask InitializeAsync() => await _redis.StartAsync();

    public ValueTask DisposeAsync() => _redis.DisposeAsync();

    [Fact]
    public async Task Requests_wait_for_the_timeout_once_and_stay_limited()
    {
        await using var api = CreateApi(limit: 15, timeout: "00:00:01", retryDelay: "00:01:00");
        using var client = api.CreateApiClient();
        await api.WaitForSharedLimitsAsync();
        var email = await api.CreateUserAsync();
        var ip = ProtectionApi.NewIp();
        await _redis.PauseAsync(TestContext.Current.CancellationToken);

        var stopwatch = Stopwatch.StartNew();
        Assert.Equal(HttpStatusCode.OK, await client.LoginFromAsync(ip, email).GetStatusAsync());
        var statuses = new List<HttpStatusCode>();

        for (var attempt = 0; attempt < 20; attempt++)
        {
            statuses.Add(await client.GetMeAsync(ip).GetStatusAsync());
        }

        stopwatch.Stop();
        await _redis.UnpauseAsync(TestContext.Current.CancellationToken);

        Assert.Equal(14, statuses.Count(status => status == HttpStatusCode.Unauthorized));
        Assert.Equal(6, statuses.Count(status => status == HttpStatusCode.TooManyRequests));
        Assert.InRange(stopwatch.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Instances_return_to_the_shared_limit_without_a_restart()
    {
        await using var first = CreateApi(limit: 1, timeout: "00:00:00.250", retryDelay: "00:00:01");
        await using var second = CreateApi(limit: 1, timeout: "00:00:00.250", retryDelay: "00:00:01");
        using var firstClient = first.CreateApiClient();
        using var secondClient = second.CreateApiClient();
        await first.WaitForSharedLimitsAsync();
        await second.WaitForSharedLimitsAsync();

        await _redis.PauseAsync(TestContext.Current.CancellationToken);
        var ipDuringOutage = ProtectionApi.NewIp();
        Assert.Equal(HttpStatusCode.Unauthorized, await firstClient.GetMeAsync(ipDuringOutage).GetStatusAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, await secondClient.GetMeAsync(ipDuringOutage).GetStatusAsync());
        await firstClient.GetMeAsync(ipDuringOutage).AssertRateLimitedAsync();
        await _redis.UnpauseAsync(TestContext.Current.CancellationToken);

        await first.WaitForSharedLimitsAsync();
        await second.WaitForSharedLimitsAsync();
        var ip = ProtectionApi.NewIp();
        Assert.Equal(HttpStatusCode.Unauthorized, await firstClient.GetMeAsync(ip).GetStatusAsync());
        await secondClient.GetMeAsync(ip).AssertRateLimitedAsync();
    }

    private IdentityApi CreateApi(int limit, string timeout, string retryDelay) =>
        ProtectionApi.Create(
            database,
            _redis.GetConnectionString(),
            new Dictionary<string, string>(ProtectionApi.Limit("RateLimiting:ApiPerClientIp", limit))
            {
                ["RateLimiting:RedisTimeout"] = timeout,
                ["RateLimiting:RedisRetryDelay"] = retryDelay,
            });
}
