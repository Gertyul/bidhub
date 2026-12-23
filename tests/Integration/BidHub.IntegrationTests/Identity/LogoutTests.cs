using System.Net;
using Xunit;

namespace BidHub.IntegrationTests.Identity;

public sealed class LogoutTests(IdentityDatabaseFixture database)
{
    [Fact]
    public async Task Logout_deletes_the_cookie_and_closes_the_session()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var token = await client.LoginForRefreshTokenAsync(await api.CreateUserAsync());

        using var logout = await client.LogoutAsync(token);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        var cookie = logout.ReadRefreshCookie();
        Assert.Equal(string.Empty, cookie.Value.ToString());
        Assert.Equal("/api/auth", cookie.Path.ToString());
        Assert.True(cookie.Expires < DateTimeOffset.UtcNow);

        using var refresh = await client.RefreshAsync(token);
        await refresh.AssertProblemAsync(HttpStatusCode.Unauthorized, "invalid_refresh_token");
    }

    [Fact]
    public async Task Logout_without_a_cookie_succeeds()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();

        using var logout = await client.LogoutAsync(refreshToken: null);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
    }
}
