using System.Net;
using System.Text.Json;
using BidHub.Catalog.Domain;
using BidHub.Identity.Domain;
using BidHub.IntegrationTests.Identity;
using BidHub.IntegrationTests.Protection;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

public sealed class LotValidationTests(CatalogDatabaseFixture stores)
{
    [Theory]
    [InlineData("""{"title":"ab"}""", "title")]
    [InlineData("""{"title":"Pearl\nwatch"}""", "title")]
    [InlineData("""{"category":"cars"}""", "category")]
    [InlineData("""{"description":"Gold\u0000case"}""", "description")]
    [InlineData("""{"startPriceCents":0}""", "startPriceCents")]
    [InlineData("""{"startPriceCents":150}""", "startPriceCents")]
    [InlineData("""{"startPriceCents":100000100}""", "startPriceCents")]
    [InlineData("""{"startsAt":"2030-01-01T00:00:00Z","endsAt":"2030-01-01T00:59:00Z"}""", "endsAt")]
    [InlineData("""{"startsAt":"2030-01-01T00:00:00Z","endsAt":"2030-02-01T00:00:00Z"}""", "endsAt")]
    [InlineData("""{"attributes":{"mileage":10}}""", "attributes.mileage")]
    [InlineData("""{"attributes":{"type":"Sundial"}}""", "attributes.type")]
    [InlineData("""{"attributes":{"year":"1790"}}""", "attributes.year")]
    [InlineData("""{"attributes":{"year":1790.5}}""", "attributes.year")]
    [InlineData("""{"attributes":{"year":2101}}""", "attributes.year")]
    [InlineData("""{"attributes":{"working":"yes"}}""", "attributes.working")]
    [InlineData("""{"attributes":{"maker":{"$ne":""}}}""", "attributes.maker")]
    [InlineData("""{"attributes":{"$where":"1"}}""", "attributes.$where")]
    public async Task Invalid_field_is_named(string changes, string field)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var body = new Dictionary<string, object?> { ["title"] = "Pearl watch", ["category"] = "clocks-and-watches" };

        foreach (var (key, value) in JsonSerializer.Deserialize<Dictionary<string, object?>>(changes)!)
        {
            body[key] = value;
        }

        using var response = await api.SendAsync(HttpMethod.Post, "/api/lots", api.NewToken(Role.Seller), body);

        Assert.Equal([field], await ReadErrorsAsync(response));
    }

    [Theory]
    [InlineData("status", "Scheduled")]
    [InlineData("sellerId", "0198f000-0000-7000-8000-000000000000")]
    public async Task Server_owned_field_is_rejected(string field, string value)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var body = api.NewLot();
        body[field] = value;

        using var response = await api.SendAsync(HttpMethod.Post, "/api/lots", api.NewToken(Role.Seller), body);

        await response.AssertProblemAsync(HttpStatusCode.BadRequest, "bad_request");
    }

    [Fact]
    public async Task Incomplete_draft_is_saved_but_not_submitted()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateLotAsync(seller, new { title = "Pearl watch", category = "clocks-and-watches" });

        using var response = await api.SubmitAsync(seller, lot);

        Assert.Equal(
            [
                "attributes.movement", "attributes.type", "attributes.working",
                "description", "endsAt", "photos", "startPriceCents", "startsAt",
            ],
            await ReadErrorsAsync(response));
        Assert.Equal("Draft", CatalogApi.Status(await api.ReadOwnAsync(seller, lot)));
    }

    [Theory]
    [InlineData(0.9, false)]
    [InlineData(1.1, true)]
    [InlineData((24 * 90) - 1, true)]
    [InlineData((24 * 90) + 1, false)]
    public async Task Start_time_is_checked_on_submission(double hours, bool isAccepted)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var body = api.NewLot();
        var startsAt = api.Host.Time.GetUtcNow().AddHours(hours);
        body["startsAt"] = startsAt;
        body["endsAt"] = startsAt.AddDays(1);
        var lot = await api.CreateReadyLotAsync(seller, body);

        using var response = await api.SubmitAsync(seller, lot);

        if (isAccepted)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
        else
        {
            Assert.Equal(["startsAt"], await ReadErrorsAsync(response));
        }
    }

    [Theory]
    [InlineData("Too short")]
    [InlineData("")]
    public async Task Return_requires_a_reason(string reason)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var lot = await api.CreateLotInAsync(LotStatus.InReview, api.NewToken(Role.Seller));

        using var response = await api.SendAsync(
            HttpMethod.Post,
            $"/api/moderation/lots/{CatalogApi.Id(lot)}/return",
            api.NewToken(Role.Moderator),
            new { submission = 1, reason });

        Assert.Equal(["reason"], await ReadErrorsAsync(response));
    }

    [Fact]
    public async Task Html_is_stored_as_plain_text()
    {
        const string Description = "<script>alert(1)</script> <img src=x onerror=alert(1)>";
        await using var api = await CatalogApi.StartAsync(stores);
        var body = api.NewLot();
        body["description"] = Description;

        var lot = await api.CreateLotAsync(api.NewToken(Role.Seller), body);

        Assert.Equal(Description, lot.GetProperty("description").GetString());
    }

    [Fact]
    public async Task Lot_creation_is_limited_for_each_seller()
    {
        await using var api = await CatalogApi.StartAsync(
            stores,
            settings: ProtectionApi.Limit("Catalog:RateLimits:LotCreationPerSeller", 2));
        var seller = api.NewToken(Role.Seller);
        await api.CreateLotAsync(seller);
        await api.CreateLotAsync(seller);

        using var refused = await api.SendAsync(HttpMethod.Post, "/api/lots", seller, api.NewLot());

        await refused.AssertProblemAsync(HttpStatusCode.TooManyRequests, "rate_limited");
        await api.CreateLotAsync(api.NewToken(Role.Seller));
    }

    [Fact]
    public async Task Categories_describe_their_attributes()
    {
        await using var api = await CatalogApi.StartAsync(stores);

        var categories = (await api.ReadAsync("/api/categories")).EnumerateArray().ToArray();

        Assert.Equal(8, categories.Length);
        Assert.All(categories, category => Assert.InRange(category.GetProperty("attributes").GetArrayLength(), 3, 5));
    }

    private static async Task<string[]> ReadErrorsAsync(HttpResponseMessage response) =>
    [
        .. (await response.AssertProblemAsync(HttpStatusCode.BadRequest, "validation_failed"))
            .GetProperty("errors")
            .EnumerateObject()
            .Select(error => error.Name)
            .Order(StringComparer.Ordinal),
    ];
}
