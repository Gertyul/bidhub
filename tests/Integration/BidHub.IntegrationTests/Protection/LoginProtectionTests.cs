using System.Net;
using BidHub.Identity;
using BidHub.Identity.Application;
using BidHub.IntegrationTests.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace BidHub.IntegrationTests.Protection;

public sealed class LoginProtectionTests(IdentityDatabaseFixture database, RedisFixture redis)
{
    private const string WrongPassword = "wrong password value";

    private static readonly Dictionary<string, string> SmallAccountLimit = new[]
        {
            ProtectionApi.Limit("Identity:RateLimits:LoginPerClientIpAndAccount", 2),
            ProtectionApi.Limit("Identity:RateLimits:LoginPerAccount", 3),
        }
        .SelectMany(settings => settings)
        .ToDictionary();

    [Theory]
    [InlineData(true, 20)]
    [InlineData(true, 1000)]
    [InlineData(false, 20)]
    [InlineData(false, 1000)]
    public async Task One_ip_cannot_block_the_owner_on_an_unknown_device(bool useRedis, int loginsPerIp)
    {
        await using var api = ProtectionApi.Create(
            database,
            useRedis ? redis.ConnectionString : ProtectionApi.UnavailableRedis,
            new Dictionary<string, string>
            {
                ["Identity:RateLimits:LoginPerClientIp:Limit"] = $"{loginsPerIp}",
                ["Identity:RateLimits:LoginPerAccount:Limit"] = "6",
            });
        using var client = api.CreateApiClient();
        var email = await api.CreateUserAsync();
        var attackerIp = ProtectionApi.NewIp();

        if (useRedis)
        {
            await api.WaitForSharedLimitsAsync();
        }

        var statuses = new List<HttpStatusCode>();

        for (var attempt = 0; attempt < 100; attempt++)
        {
            statuses.Add(await client.LoginFromAsync(attackerIp, email, WrongPassword).GetStatusAsync());
        }

        Assert.Equal(5, statuses.Count(status => status == HttpStatusCode.Unauthorized));
        Assert.Equal(95, statuses.Count(status => status == HttpStatusCode.TooManyRequests));
        Assert.Equal(HttpStatusCode.OK, await client.LoginFromAsync(ProtectionApi.NewIp(), email).GetStatusAsync());
    }

    [Fact]
    public async Task Owner_logs_in_from_a_known_device_during_a_distributed_attack()
    {
        await using var api = ProtectionApi.Create(database, redis.ConnectionString, SmallAccountLimit);
        using var client = api.CreateApiClient();
        await api.WaitForSharedLimitsAsync();
        var email = await api.CreateUserAsync();
        var deviceToken = await LoginForDeviceTokenAsync(client, email);
        await ExhaustAccountAsync(client, email);

        await client.LoginFromAsync(ProtectionApi.NewIp(), email).AssertRateLimitedAsync();
        using var login = await client.LoginFromAsync(ProtectionApi.NewIp(), email, deviceToken: deviceToken);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Theory]
    [InlineData("forged")]
    [InlineData("tampered")]
    [InlineData("expired")]
    [InlineData("another account")]
    [InlineData("access token key")]
    public async Task Invalid_device_token_gives_no_separate_limit(string kind)
    {
        await using var api = ProtectionApi.Create(database, redis.ConnectionString, SmallAccountLimit);
        using var client = api.CreateApiClient();
        await api.WaitForSharedLimitsAsync();
        var email = await api.CreateUserAsync();
        var valid = await LoginForDeviceTokenAsync(client, email);
        var deviceToken = kind switch
        {
            "forged" => new string('A', valid.Length),
            "tampered" => (valid[0] == 'A' ? 'B' : 'A') + valid[1..],
            "expired" => valid,
            "another account" => await LoginForDeviceTokenAsync(client, await api.CreateUserAsync()),
            _ => IssueWithSigningKey(api, email),
        };
        await ExhaustAccountAsync(client, email);

        if (kind == "expired")
        {
            api.Time.Advance(TimeSpan.FromDays(180));
        }

        await client.LoginFromAsync(ProtectionApi.NewIp(), email, deviceToken: deviceToken).AssertRateLimitedAsync();
    }

    [Fact]
    public async Task Device_token_does_not_replace_the_password_and_has_its_own_limit()
    {
        await using var api = ProtectionApi.Create(
            database, redis.ConnectionString, ProtectionApi.Limit("Identity:RateLimits:LoginPerDevice", 2));
        using var client = api.CreateApiClient();
        await api.WaitForSharedLimitsAsync();
        var email = await api.CreateUserAsync();
        var deviceToken = await LoginForDeviceTokenAsync(client, email);

        using var response = await client.LoginFromAsync(ProtectionApi.NewIp(), email, WrongPassword, deviceToken);
        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "invalid_credentials");
        Assert.False(response.Headers.Contains(HeaderNames.SetCookie));
        using var me = await client.GetMeAsync(ProtectionApi.NewIp(), ("Cookie", $"bidhub_device={deviceToken}"));
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);

        await client.LoginFromAsync(ProtectionApi.NewIp(), email, WrongPassword, deviceToken).GetStatusAsync();
        await client.LoginFromAsync(ProtectionApi.NewIp(), email, deviceToken: deviceToken).AssertRateLimitedAsync();
    }

    [Fact]
    public async Task Device_cookie_is_protected_and_contains_no_email()
    {
        await using var api = ProtectionApi.Create(database, ProtectionApi.UnavailableRedis);
        using var client = api.CreateApiClient();
        var email = await api.CreateUserAsync();

        using var login = await client.LoginFromAsync(ProtectionApi.NewIp(), email);
        var cookie = login.ReadDeviceCookie();

        Assert.True(cookie.HttpOnly);
        Assert.True(cookie.Secure);
        Assert.Equal(SameSiteMode.Strict, cookie.SameSite);
        Assert.Equal("/api/auth/login", cookie.Path.ToString());
        Assert.Equal(180, (cookie.Expires!.Value - api.Time.GetUtcNow()).TotalDays, tolerance: 0.001);
        var bytes = System.Buffers.Text.Base64Url.DecodeFromChars(cookie.Value.AsSpan());
        Assert.DoesNotContain(email, System.Text.Encoding.Latin1.GetString(bytes), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Rate_limited_response_does_not_reveal_whether_the_account_exists()
    {
        await using var api = ProtectionApi.Create(database, redis.ConnectionString, SmallAccountLimit);
        using var client = api.CreateApiClient();
        await api.WaitForSharedLimitsAsync();
        var existing = await GetDenialAsync(client, await api.CreateUserAsync());
        var unknown = await GetDenialAsync(client, IdentityApi.NewEmail());

        Assert.Equal(existing.Attempts, unknown.Attempts);
        Assert.Equal(existing.Problem, unknown.Problem);
        Assert.Equal(existing.HeaderNames, unknown.HeaderNames);
        Assert.Equal(existing.RetryAfter.TotalSeconds, unknown.RetryAfter.TotalSeconds, tolerance: 2);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Logs_contain_no_email(bool useRedis)
    {
        var logs = new CollectingLoggerProvider();
        await using var api = ProtectionApi.Create(
            database,
            useRedis ? redis.ConnectionString : ProtectionApi.UnavailableRedis,
            SmallAccountLimit,
            services => services.AddLogging(logging => logging.AddTraceCollector(logs)));
        using var client = api.CreateApiClient();

        if (useRedis)
        {
            await api.WaitForSharedLimitsAsync();
        }

        var email = await api.CreateUserAsync();
        var registration = new { email, password = IdentityApi.Password, displayName = "Test User" };
        Assert.Equal(
            HttpStatusCode.Conflict,
            await client.SendAsync(HttpMethod.Post, "/api/auth/register", ProtectionApi.NewIp(), registration).GetStatusAsync());
        await LoginForDeviceTokenAsync(client, email);
        await ExhaustAccountAsync(client, email);

        Assert.NotEmpty(logs.Messages);
        Assert.DoesNotContain(logs.Messages, message => message.Contains(email, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<string> LoginForDeviceTokenAsync(HttpClient client, string email)
    {
        using var login = await client.LoginFromAsync(ProtectionApi.NewIp(), email);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        return login.ReadDeviceToken();
    }

    private static async Task ExhaustAccountAsync(HttpClient client, string email)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            if (await client.LoginFromAsync(ProtectionApi.NewIp(), email, WrongPassword).GetStatusAsync()
                == HttpStatusCode.TooManyRequests)
            {
                return;
            }
        }

        Assert.Fail("The account limit was not reached.");
    }

    private static async Task<Denial> GetDenialAsync(HttpClient client, string email)
    {
        for (var attempt = 1; attempt < 10; attempt++)
        {
            using var response = await client.LoginFromAsync(ProtectionApi.NewIp(), email, WrongPassword);

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var problem = await response.ReadJsonAsync();

                return new Denial(
                    attempt,
                    string.Join('\n', problem.EnumerateObject().Where(property => property.Name != "traceId")),
                    string.Join('\n', response.Headers.Select(header => header.Key)),
                    response.Headers.RetryAfter!.Delta!.Value);
            }
        }

        throw new InvalidOperationException("The account limit was not reached.");
    }

    private static string IssueWithSigningKey(IdentityApi api, string email)
    {
        var signingKey = api.Services.GetRequiredService<IOptions<IdentityModuleOptions>>().Value.SigningKey;

        return new DeviceTokens(Options.Create(new IdentityModuleOptions { DeviceKey = signingKey }), api.Time)
            .Issue(email, Guid.NewGuid())
            .Value;
    }

    private sealed record Denial(int Attempts, string Problem, string HeaderNames, TimeSpan RetryAfter);
}
