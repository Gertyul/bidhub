using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BidHub.IntegrationTests.Identity;
using BidHub.Web.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Xunit;

namespace BidHub.IntegrationTests.Protection;

internal static class ProtectionApi
{
    public const string UnavailableRedis = "unused.invalid";
    private const string ClientIpHeader = "Test-Client-Ip";

    public static IdentityApi Create(
        IdentityDatabaseFixture database,
        string redis,
        Dictionary<string, string>? settings = null,
        Action<IServiceCollection>? configureServices = null,
        string environment = "Development") =>
        new(
            database.ConnectionString,
            environment,
            new Dictionary<string, string>(settings ?? []) { ["ConnectionStrings:Redis"] = redis },
            services =>
            {
                services.AddSingleton<IStartupFilter, ClientIpFromHeader>();
                configureServices?.Invoke(services);
            });

    public static Dictionary<string, string> Limit(string path, int limit, string period = "01:00:00") => new()
    {
        [$"{path}:Limit"] = $"{limit}",
        [$"{path}:Period"] = period,
    };

    public static string NewIp() => new IPAddress([10, .. RandomNumberGenerator.GetBytes(3)]).ToString();

    public static async Task WaitForSharedLimitsAsync(this IdentityApi api)
    {
        var limiter = api.Services.GetRequiredService<IRateLimiter>();
        var redis = api.Services.GetRequiredService<IConnectionMultiplexer>();
        var rule = new RateLimitRule(1, TimeSpan.FromMinutes(1));

        for (var attempt = 0; attempt < 300; attempt++)
        {
            var partition = Guid.NewGuid().ToString("N");
            await limiter.AcquireAsync("probe", rule, partition);

            if (redis.IsConnected && await redis.GetDatabase().KeyExistsAsync($"bidhub:ratelimit:probe:{partition}"))
            {
                return;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Fail("The instance did not switch to the shared limits.");
    }

    public static async Task<HttpResponseMessage> SendAsync(
        this HttpClient client,
        HttpMethod method,
        string path,
        string? ip,
        object? body = null,
        params (string Name, string Value)[] headers)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Content = body is null ? null : JsonContent.Create(body);

        if (ip is not null)
        {
            request.Headers.Add(ClientIpHeader, ip);
        }

        foreach (var (name, value) in headers)
        {
            request.Headers.Add(name, value);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static Task<HttpResponseMessage> GetMeAsync(
        this HttpClient client,
        string? ip,
        params (string Name, string Value)[] headers) =>
        client.SendAsync(HttpMethod.Get, "/api/auth/me", ip, headers: headers);

    public static Task<HttpResponseMessage> LoginFromAsync(
        this HttpClient client,
        string ip,
        string email,
        string password = IdentityApi.Password,
        string? deviceToken = null) =>
        client.SendAsync(
            HttpMethod.Post,
            "/api/auth/login",
            ip,
            new { email, password },
            deviceToken is null ? [] : [("Cookie", $"bidhub_device={deviceToken}")]);

    public static async Task<HttpStatusCode> GetStatusAsync(this Task<HttpResponseMessage> request)
    {
        using var response = await request;

        return response.StatusCode;
    }

    public static async Task AssertRateLimitedAsync(this Task<HttpResponseMessage> request)
    {
        using var response = await request;
        await response.AssertProblemAsync(HttpStatusCode.TooManyRequests, "rate_limited");
        Assert.True(response.Headers.RetryAfter?.Delta >= TimeSpan.FromSeconds(1));
    }

    private sealed class ClientIpFromHeader : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, following) =>
            {
                if (IPAddress.TryParse(context.Request.Headers[ClientIpHeader], out var address))
                {
                    context.Connection.RemoteIpAddress = address;
                }

                return following(context);
            });
            next(app);
        };
    }
}
