using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace BidHub.IntegrationTests.Identity;

public sealed class RegistrationTests(IdentityDatabaseFixture database)
{
    [Fact]
    public async Task Registration_creates_a_buyer_who_can_log_in()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var email = IdentityApi.NewEmail();

        using var response = await RegisterAsync(client, email);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.False(response.Headers.Contains(HeaderNames.SetCookie));
        var profile = await response.ReadJsonAsync();
        Assert.Equal(["Buyer"], profile.GetProperty("roles").EnumerateArray().Select(role => role.GetString()));

        var passwordHash = await api.QueryAsync(db =>
            db.Users.Where(user => user.Email == email).Select(user => user.PasswordHash).SingleAsync());
        Assert.StartsWith("$argon2id$v=19$m=19456,t=2,p=1$", passwordHash, StringComparison.Ordinal);

        using var login = await client.LoginAsync(email);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Theory]
    [InlineData("roles", "Moderator")]
    [InlineData("role", "Manager")]
    public async Task Role_cannot_be_requested_at_registration(string field, string role)
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var email = IdentityApi.NewEmail();
        var body = new Dictionary<string, object>
        {
            ["email"] = email,
            ["password"] = IdentityApi.Password,
            ["displayName"] = "Test User",
            [field] = field == "roles" ? new[] { role } : role,
        };

        using var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            body,
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "bad_request");
        Assert.False(await api.QueryAsync(db => db.Users.AnyAsync(user => user.Email == email)));
    }

    [Fact]
    public async Task Simultaneous_registrations_create_one_account()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        var email = IdentityApi.NewEmail();

        var responses = await Task.WhenAll(
            Task.Run(() => RegisterAsync(client, email)),
            Task.Run(() => RegisterAsync(client, email.ToUpperInvariant())));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
        var duplicate = Assert.Single(responses, response => response.StatusCode != HttpStatusCode.Created);
        await duplicate.AssertProblemAsync(HttpStatusCode.Conflict, "email_taken");
    }

    [Theory]
    [InlineData("not-an-email", IdentityApi.Password, "Test User", "email")]
    [InlineData("nul\0byte@example.com", IdentityApi.Password, "Test User", "email")]
    [InlineData("user@example.com", "too short", "Test User", "password")]
    [InlineData("user@example.com", IdentityApi.Password, " A ", "displayName")]
    [InlineData("user@example.com", IdentityApi.Password, "Nul\0byte", "displayName")]
    [InlineData(null, IdentityApi.Password, "Test User", "email")]
    public async Task Invalid_fields_are_reported(string? email, string password, string displayName, string field)
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();

        using var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new { email, password, displayName },
            TestContext.Current.CancellationToken);

        var problem = await response.AssertProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal([field], problem.GetProperty("errors").EnumerateObject().Select(error => error.Name));
    }

    [Fact]
    public async Task Malformed_json_is_a_problem_response()
    {
        await using var api = new IdentityApi(database.ConnectionString);
        using var client = api.CreateApiClient();
        using var content = new StringContent("{", Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(
            "/api/auth/register",
            content,
            TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email) =>
        client.PostAsJsonAsync(
            "/api/auth/register",
            new { email, password = IdentityApi.Password, displayName = "Test User" },
            TestContext.Current.CancellationToken);
}
