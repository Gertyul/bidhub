using System.Net;
using System.Text;
using BidHub.Identity.Application;
using BidHub.Identity.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace BidHub.IntegrationTests.Identity;

public sealed class LoginTests(IdentityDatabaseFixture database)
{
    [Fact]
    public async Task Login_returns_a_working_access_token_for_15_minutes()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var email = await api.CreateUserAsync();

        using var login = await client.LoginAsync(email.ToUpperInvariant());
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.True(login.Headers.CacheControl?.NoStore);
        var accessToken = await login.ReadAccessTokenAsync();
        var jwt = new JsonWebToken(accessToken);
        Assert.Equal(TimeSpan.FromMinutes(15), jwt.ValidTo - jwt.IssuedAt);

        using var me = await client.GetWithTokenAsync("/api/auth/me", accessToken);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        var profile = await me.ReadJsonAsync();
        Assert.Equal(email, profile.GetProperty("email").GetString());
        Assert.Equal(["Buyer"], profile.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));
    }

    [Fact]
    public async Task Refresh_token_is_only_in_a_protected_cookie_and_stored_as_a_hash()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();

        using var login = await client.LoginAsync(await api.CreateUserAsync());
        var cookie = login.ReadRefreshCookie();
        var refreshToken = login.ReadRefreshToken();

        Assert.True(cookie.HttpOnly);
        Assert.True(cookie.Secure);
        Assert.Equal(SameSiteMode.Strict, cookie.SameSite);
        Assert.Equal("/api/auth", cookie.Path.ToString());
        Assert.DoesNotContain(
            refreshToken,
            await login.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        var plainBytes = Encoding.UTF8.GetBytes(refreshToken);
        var hash = RefreshTokenSecret.Hash(refreshToken);
        Assert.False(await api.QueryAsync(db => db.RefreshTokens.AnyAsync(token => token.TokenHash == plainBytes)));
        Assert.True(await api.QueryAsync(db => db.RefreshTokens.AnyAsync(token => token.TokenHash == hash)));
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_are_indistinguishable()
    {
        var hasher = new CountingPasswordHasher();
        await using var api = new IdentityApi(
            database.ConnectionString,
            configureServices: services => services.AddSingleton<IPasswordHasher>(hasher));
        using var client = api.CreateApiClient();
        var email = await api.CreateUserAsync();

        using var wrongPassword = await client.LoginAsync(email, "wrong password value");
        Assert.Equal(1, hasher.VerifyCount);
        using var unknownEmail = await client.LoginAsync(IdentityApi.NewEmail(), "wrong password value");
        Assert.Equal(2, hasher.VerifyCount);

        var first = await wrongPassword.AssertProblemAsync(HttpStatusCode.Unauthorized, "invalid_credentials");
        var second = await unknownEmail.AssertProblemAsync(HttpStatusCode.Unauthorized, "invalid_credentials");
        Assert.Equal(first.GetProperty("title").GetString(), second.GetProperty("title").GetString());
        Assert.Equal(first.GetProperty("detail").GetString(), second.GetProperty("detail").GetString());
        Assert.Equal(
            first.EnumerateObject().Select(property => property.Name),
            second.EnumerateObject().Select(property => property.Name));
        Assert.False(wrongPassword.Headers.Contains(HeaderNames.SetCookie));
        Assert.False(unknownEmail.Headers.Contains(HeaderNames.SetCookie));
    }

    [Fact]
    public void Decoy_hash_costs_the_same_as_a_real_hash()
    {
        var hasher = new Argon2PasswordHasher();

        Assert.Equal(ReadParameters(hasher.Hash(IdentityApi.Password)), ReadParameters(hasher.DecoyHash));

        static string[] ReadParameters(string hash) => hash.Split('$')[..4];
    }

    private sealed class CountingPasswordHasher : IPasswordHasher
    {
        private readonly Argon2PasswordHasher _inner = new();

        public int VerifyCount { get; private set; }

        public string DecoyHash => _inner.DecoyHash;

        public string Hash(string password) => _inner.Hash(password);

        public bool Verify(string password, string passwordHash)
        {
            VerifyCount++;

            return _inner.Verify(password, passwordHash);
        }
    }
}
