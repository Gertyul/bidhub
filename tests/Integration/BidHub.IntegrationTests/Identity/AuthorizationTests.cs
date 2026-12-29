using System.Net;
using BidHub.Identity.Domain;
using BidHub.Web.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BidHub.IntegrationTests.Identity;

public sealed class AuthorizationTests(IdentityDatabaseFixture database)
{
    [Theory]
    [InlineData(AccessPolicies.Moderator, null, HttpStatusCode.Unauthorized)]
    [InlineData(AccessPolicies.Moderator, Role.Buyer, HttpStatusCode.Forbidden)]
    [InlineData(AccessPolicies.Moderator, Role.Seller, HttpStatusCode.Forbidden)]
    [InlineData(AccessPolicies.Moderator, Role.Manager, HttpStatusCode.Forbidden)]
    [InlineData(AccessPolicies.Moderator, Role.Moderator, HttpStatusCode.OK)]
    [InlineData(AccessPolicies.Seller, null, HttpStatusCode.Unauthorized)]
    [InlineData(AccessPolicies.Seller, Role.Buyer, HttpStatusCode.Forbidden)]
    [InlineData(AccessPolicies.Seller, Role.Moderator, HttpStatusCode.Forbidden)]
    [InlineData(AccessPolicies.Seller, Role.Seller, HttpStatusCode.OK)]
    [InlineData(AccessPolicies.Manager, null, HttpStatusCode.Unauthorized)]
    [InlineData(AccessPolicies.Manager, Role.Buyer, HttpStatusCode.Forbidden)]
    [InlineData(AccessPolicies.Manager, Role.Moderator, HttpStatusCode.Forbidden)]
    [InlineData(AccessPolicies.Manager, Role.Manager, HttpStatusCode.OK)]
    public async Task Policy_admits_only_its_role(string policy, string? role, HttpStatusCode expected)
    {
        await using var api = new IdentityApi(
            database.ConnectionString,
            configureServices: services => services.AddSingleton<IStartupFilter>(new ProtectedRoute(policy)));
        using var client = api.CreateApiClient();
        var accessToken = role is null
            ? null
            : await client.LoginForAccessTokenAsync(await api.CreateUserAsync(role));

        using var response = await client.GetWithTokenAsync(ProtectedRoute.Path, accessToken);

        Assert.Equal(expected, response.StatusCode);

        if (expected != HttpStatusCode.OK)
        {
            await response.AssertProblemAsync(
                expected,
                expected == HttpStatusCode.Unauthorized ? "unauthorized" : "forbidden");
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-token")]
    public async Task Current_user_requires_a_valid_token(string? accessToken)
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();

        using var response = await client.GetWithTokenAsync("/api/auth/me", accessToken);

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        await using var foreignApi = new IdentityApi(
            database.ConnectionString,
            settings: new Dictionary<string, string> { ["Identity:SigningKey"] = new('x', 32) });
        using var client = api.CreateApiClient();
        using var foreignClient = foreignApi.CreateApiClient();
        var accessToken = await foreignClient.LoginForAccessTokenAsync(await foreignApi.CreateUserAsync());

        using var response = await client.GetWithTokenAsync("/api/auth/me", accessToken);

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
    }

    private sealed class ProtectedRoute(string policy) : IStartupFilter
    {
        public const string Path = "/test/protected";

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.UseStatusCodePages();
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseEndpoints(routes => routes.MapGet(Path, () => "ok").RequireAuthorization(policy));
            next(app);
        };
    }
}
