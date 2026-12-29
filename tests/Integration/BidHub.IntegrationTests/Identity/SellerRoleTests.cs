using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BidHub.IntegrationTests.Identity;

public sealed class SellerRoleTests(IdentityDatabaseFixture database)
{
    private const string Path = "/api/auth/me/roles/seller";

    [Fact]
    public async Task Buyer_becomes_a_seller_after_the_next_refresh()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        using var login = await client.LoginAsync(await api.CreateUserAsync());
        var accessToken = await login.ReadAccessTokenAsync();

        using var response = await client.SendWithTokenAsync(HttpMethod.Put, Path, accessToken);
        using var refresh = await client.RefreshAsync(login.ReadRefreshToken());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(["Buyer", "Seller"], ReadStrings((await response.ReadJsonAsync()).GetProperty("roles")));
        Assert.DoesNotContain("Seller", ReadRoles(accessToken));
        Assert.Contains("Seller", ReadRoles(await refresh.ReadAccessTokenAsync()));
    }

    [Fact]
    public async Task Simultaneous_requests_add_the_role_once()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var email = await api.CreateUserAsync();
        var accessToken = await client.LoginForAccessTokenAsync(email);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => client.SendWithTokenAsync(HttpMethod.Put, Path, accessToken)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(
            ["Buyer", "Seller"],
            await api.QueryAsync(db => db.Users.Where(user => user.Email == email).Select(user => user.Roles).SingleAsync()));
    }

    [Fact]
    public async Task Guest_cannot_become_a_seller()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();

        using var response = await client.SendWithTokenAsync(HttpMethod.Put, Path, accessToken: null);

        await response.AssertProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");
    }

    private static string[] ReadRoles(string accessToken)
    {
        var payload = accessToken.Split('.')[1].Replace('-', '+').Replace('_', '/');
        var json = Encoding.UTF8.GetString(
            Convert.FromBase64String(payload.PadRight(payload.Length + ((4 - (payload.Length % 4)) % 4), '=')));
        using var document = JsonDocument.Parse(json);
        var role = document.RootElement.GetProperty("role");

        return role.ValueKind == JsonValueKind.Array ? ReadStrings(role) : [role.GetString()!];
    }

    private static string[] ReadStrings(JsonElement array) =>
        [.. array.EnumerateArray().Select(item => item.GetString()!)];
}
