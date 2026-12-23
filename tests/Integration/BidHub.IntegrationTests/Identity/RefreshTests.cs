using System.Net;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace BidHub.IntegrationTests.Identity;

public sealed class RefreshTests(IdentityDatabaseFixture database)
{
    private static readonly TimeSpan DefaultWindow = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Refresh_rotates_the_token_and_returns_a_working_access_token()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var first = await client.LoginForRefreshTokenAsync(await api.CreateUserAsync());

        using var refresh = await client.RefreshAsync(first);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        Assert.NotEqual(first, refresh.ReadRefreshToken());

        using var me = await client.GetWithTokenAsync("/api/auth/me", await refresh.ReadAccessTokenAsync());
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Reusing_an_old_token_after_the_window_closes_the_session()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var first = await client.LoginForRefreshTokenAsync(await api.CreateUserAsync());
        var second = await RotateAsync(client, first);

        api.Time.Advance(DefaultWindow);

        await AssertRejectedAsync(client, first);
        await AssertRejectedAsync(client, second);
    }

    [Fact]
    public async Task Reusing_an_old_token_does_not_close_other_sessions()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var email = await api.CreateUserAsync();
        var stolen = await client.LoginForRefreshTokenAsync(email);
        var otherSession = await client.LoginForRefreshTokenAsync(email);
        await RotateAsync(client, stolen);

        api.Time.Advance(DefaultWindow);

        await AssertRejectedAsync(client, stolen);
        await RotateAsync(client, otherSession);
    }

    [Fact]
    public async Task Reusing_a_token_rotated_twice_closes_the_session_within_the_window()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var first = await client.LoginForRefreshTokenAsync(await api.CreateUserAsync());
        var second = await RotateAsync(client, first);
        var third = await RotateAsync(client, second);

        await AssertRejectedAsync(client, first);
        await AssertRejectedAsync(client, third);
    }

    [Fact]
    public async Task Two_simultaneous_refreshes_rotate_once_and_keep_the_session()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var current = await client.LoginForRefreshTokenAsync(await api.CreateUserAsync());

        for (var attempt = 0; attempt < 20; attempt++)
        {
            var token = current;
            var responses = await Task.WhenAll(
                Task.Run(() => client.RefreshAsync(token)),
                Task.Run(() => client.RefreshAsync(token)));

            var winner = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
            var loser = Assert.Single(responses, response => response != winner);
            await loser.AssertProblemAsync(HttpStatusCode.Conflict, "refresh_already_rotated");
            Assert.False(loser.Headers.Contains(HeaderNames.SetCookie));
            current = winner.ReadRefreshToken();
        }

        await RotateAsync(client, current);
    }

    [Theory]
    [InlineData("00:00:30", 29, HttpStatusCode.Conflict)]
    [InlineData("00:00:30", 30, HttpStatusCode.Unauthorized)]
    [InlineData("00:00:00", 0, HttpStatusCode.Unauthorized)]
    public async Task Reuse_window_comes_from_configuration(string window, int elapsedSeconds, HttpStatusCode expected)
    {
        await using var api = new IdentityApi(
            database.ConnectionString,
            settings: new Dictionary<string, string> { ["Identity:RefreshReuseWindow"] = window });
        using var client = api.CreateApiClient();
        var first = await client.LoginForRefreshTokenAsync(await api.CreateUserAsync());
        await RotateAsync(client, first);

        api.Time.Advance(TimeSpan.FromSeconds(elapsedSeconds));

        using var reuse = await client.RefreshAsync(first);
        Assert.Equal(expected, reuse.StatusCode);
    }

    [Fact]
    public async Task Token_expires_after_14_days()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var token = await client.LoginForRefreshTokenAsync(await api.CreateUserAsync());

        api.Time.Advance(TimeSpan.FromDays(14));

        await AssertRejectedAsync(client, token);
    }

    [Fact]
    public async Task Session_expires_after_30_days_even_when_it_is_refreshed()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var token = await client.LoginForRefreshTokenAsync(await api.CreateUserAsync());

        for (var week = 0; week < 4; week++)
        {
            api.Time.Advance(TimeSpan.FromDays(7));
            token = await RotateAsync(client, token);
        }

        api.Time.Advance(TimeSpan.FromDays(2));

        await AssertRejectedAsync(client, token);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("unknown-token")]
    public async Task Missing_or_unknown_token_is_rejected(string? token)
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();

        await AssertRejectedAsync(client, token);
    }

    [Theory]
    [InlineData("https://evil.example")]
    [InlineData("http://localhost:5173.evil.example")]
    [InlineData("null")]
    [InlineData(null)]
    public async Task Foreign_or_missing_origin_is_rejected_without_using_the_token(string? origin)
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var token = await client.LoginForRefreshTokenAsync(await api.CreateUserAsync());

        using var refresh = await client.RefreshAsync(token, origin);
        await refresh.AssertProblemAsync(HttpStatusCode.Forbidden, "origin_not_allowed");
        using var logout = await client.LogoutAsync(token, origin);
        await logout.AssertProblemAsync(HttpStatusCode.Forbidden, "origin_not_allowed");

        await RotateAsync(client, token);
    }

    private static async Task<string> RotateAsync(HttpClient client, string token)
    {
        using var response = await client.RefreshAsync(token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return response.ReadRefreshToken();
    }

    private static async Task AssertRejectedAsync(HttpClient client, string? token)
    {
        using var response = await client.RefreshAsync(token);
        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "invalid_refresh_token");
    }
}
