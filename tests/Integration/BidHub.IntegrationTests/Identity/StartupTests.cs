using System.Net;
using BidHub.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Xunit;

namespace BidHub.IntegrationTests.Identity;

public sealed class StartupTests(IdentityDatabaseFixture database)
{
    private const string OwnSigningKey = "a-signing-key-that-belongs-to-this-test";
    private const string OwnDeviceKey = "a-device-key-that-belongs-to-this-test";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("31-bytes-long-key-is-too-short!")]
    public async Task Api_does_not_start_in_production_without_its_own_signing_key(string? signingKey)
    {
        var settings = signingKey is null
            ? []
            : new Dictionary<string, string> { ["Identity:SigningKey"] = signingKey };
        await using var api = new IdentityApi(database.ConnectionString, "Production", settings);

        var exception = Assert.Throws<OptionsValidationException>(() => api.CreateApiClient());

        Assert.Contains("Identity:SigningKey", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Api_starts_in_production_with_its_own_signing_key()
    {
        await using var api = new IdentityApi(
            database.ConnectionString,
            "Production",
            new Dictionary<string, string>
            {
                ["Identity:SigningKey"] = OwnSigningKey,
                ["Identity:DeviceKey"] = OwnDeviceKey,
            });
        using var client = api.CreateApiClient();

        using var response = await client.GetAsync("/health/live", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Api_does_not_start_with_a_negative_reuse_window()
    {
        await using var api = new IdentityApi(
            database.ConnectionString,
            settings: new Dictionary<string, string> { ["Identity:RefreshReuseWindow"] = "-00:00:01" });

        var exception = Assert.Throws<OptionsValidationException>(() => api.CreateApiClient());

        Assert.Contains("Identity:RefreshReuseWindow", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Migration_is_repeatable_and_creates_demo_accounts_in_development()
    {
        await using var api = new IdentityApi(await database.CreateEmptyDatabaseAsync());

        await api.Services.MigrateIdentityAsync(TestContext.Current.CancellationToken);
        await api.Services.MigrateIdentityAsync(TestContext.Current.CancellationToken);

        var roles = await api.QueryAsync(db => db.Users.OrderBy(user => user.Email).Select(user => user.Roles).ToListAsync());
        Assert.Equal([["Manager"], ["Moderator"], ["Buyer", "Seller"]], roles);
    }

    [Fact]
    public async Task Migration_creates_no_demo_accounts_in_production()
    {
        await using var api = new IdentityApi(
            await database.CreateEmptyDatabaseAsync(),
            "Production",
            new Dictionary<string, string>
            {
                ["Identity:SigningKey"] = OwnSigningKey,
                ["Identity:DeviceKey"] = OwnDeviceKey,
                ["Identity:DemoAccounts:0:Email"] = "moderator@bidhub.example",
                ["Identity:DemoAccounts:0:Password"] = IdentityApi.Password,
                ["Identity:DemoAccounts:0:DisplayName"] = "Demo Moderator",
                ["Identity:DemoAccounts:0:Role"] = "Moderator",
            });

        await api.Services.MigrateIdentityAsync(TestContext.Current.CancellationToken);

        Assert.False(await api.QueryAsync(db => db.Users.AnyAsync()));
    }
}
