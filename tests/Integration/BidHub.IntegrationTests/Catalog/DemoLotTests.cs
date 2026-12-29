using System.Net;
using BidHub.Catalog;
using BidHub.Catalog.Domain;
using BidHub.Identity.Domain;
using BidHub.IntegrationTests.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using MongoDB.Driver;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

public sealed class DemoLotTests(CatalogDatabaseFixture stores)
{
    private static readonly Guid Seller = Guid.NewGuid();
    private static readonly Guid Moderator = Guid.NewGuid();

    private static Dictionary<string, string> Settings => new() { ["Catalog:DemoLotsPath"] = FindDemoFolder() };

    [Fact]
    public async Task Demo_lots_pass_the_usual_steps_and_keep_their_normal_maps()
    {
        await using var api = await CatalogApi.StartAsync(stores, settings: Settings);

        await SeedAsync(api);

        var list = await api.ReadAsync("/api/lots?sort=startingSoon&pageSize=48");
        var items = list.GetProperty("items").EnumerateArray().ToArray();
        var photos = items.Select(item => item.GetProperty("photo")).ToArray();
        Assert.Equal(Enumerable.Range(1, 20), items.Select(item => item.GetProperty("number").GetInt32()));
        Assert.All(list.GetProperty("categories").EnumerateArray(), x => Assert.True(x.GetProperty("count").GetInt32() > 0));
        Assert.Equal(17, photos.Count(photo => photo.GetProperty("kind").GetString() == "Cutout"));

        foreach (var photo in photos)
        {
            var normalMap = photo.GetProperty("normalMapUrl").GetString();
            Assert.Equal(photo.GetProperty("kind").GetString() == "Cutout", normalMap is not null);

            if (normalMap is not null)
            {
                using var response = await api.SendAsync(HttpMethod.Get, normalMap);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
            }
        }

        var starts = items.Select(item => item.GetProperty("startsAt").GetDateTimeOffset() - api.Host.Time.GetUtcNow()).ToArray();
        Assert.Equal(20, starts.Distinct().Count());
        Assert.InRange(starts[0], TimeSpan.FromHours(2), TimeSpan.FromHours(12));
        Assert.InRange(starts[^1], TimeSpan.FromDays(10), TimeSpan.FromDays(14));
        Assert.Equal(20, await api.QueryAsync(db => Task.FromResult(db.Outbox.Count())));
    }

    [Fact]
    public async Task Only_started_demo_lots_are_replaced()
    {
        await using var api = await CatalogApi.StartAsync(stores, settings: Settings);
        var user = api.NewToken(Role.Seller);
        var draft = await api.CreateLotInAsync(LotStatus.Draft, user);
        var scheduled = await api.CreateLotInAsync(LotStatus.Scheduled, user);
        await SeedAsync(api);
        var before = await ReadAllAsync(api);

        await SeedAsync(api);
        Assert.Equal(before.Keys.Order(), (await ReadAllAsync(api)).Keys.Order());

        api.Host.Time.Advance(TimeSpan.FromDays(2.5));
        var expired = before.Values.Count(lot => lot.DemoKey is not null && lot.StartsAt <= api.Host.Time.GetUtcNow());
        await SeedAsync(api);
        var after = await ReadAllAsync(api);

        Assert.True(expired is > 0 and < 20);
        Assert.Equal(before.Count + expired, after.Count);
        Assert.All(before.Values, lot => Assert.Equal(lot.Version, after[lot.Id].Version));
        Assert.Contains(CatalogApi.Id(draft), after.Keys);
        Assert.Contains(CatalogApi.Id(scheduled), after.Keys);
        var upcoming = after.Values.Where(lot => lot.DemoKey is not null && lot.StartsAt > api.Host.Time.GetUtcNow()).ToArray();
        Assert.Equal(20, upcoming.Select(lot => lot.DemoKey).Distinct().Count());
        Assert.Equal(20, upcoming.Length);
    }

    [Fact]
    public async Task Demo_lots_are_refused_outside_development()
    {
        await using var api = await CatalogApi.StartAsync(stores, settings: Settings);
        await using var production = api.Host.WithWebHostBuilder(host => host
            .UseEnvironment(Environments.Production)
            .UseSetting("Identity:SigningKey", new string('s', 32))
            .UseSetting("Identity:DeviceKey", new string('d', 32)));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            production.Services.SeedDemoLotsAsync(Seller, Moderator, TestContext.Current.CancellationToken));

        Assert.Empty(await ReadAllAsync(api));
    }

    [Theory]
    [InlineData(nameof(LotStatus.Draft), 0)]
    [InlineData(nameof(LotStatus.InReview), 0)]
    [InlineData(nameof(LotStatus.InReview), 3)]
    [InlineData(nameof(LotStatus.Returned), 0)]
    public async Task Interrupted_demo_lot_is_finished_or_replaced(string status, int daysLater)
    {
        await using var api = await CatalogApi.StartAsync(stores, settings: Settings);
        var unfinished = await api.CreateLotInAsync(Enum.Parse<LotStatus>(status), api.NewToken(Role.Seller));
        await api.Lots.UpdateOneAsync(
            lot => lot.Id == CatalogApi.Id(unfinished),
            Builders<Lot>.Update.Set(lot => lot.DemoKey, "microscope"),
            cancellationToken: TestContext.Current.CancellationToken);
        api.Host.Time.Advance(TimeSpan.FromDays(daysLater));

        await SeedAsync(api);

        var lots = (await ReadAllAsync(api)).Values;
        Assert.Equal(20, lots.Count);
        Assert.All(lots, lot => Assert.Equal(LotStatus.Scheduled, lot.Status));
        Assert.Equal(20, api.ReadStoredPhotoIds().Length);
    }

    private static Task SeedAsync(CatalogApi api) =>
        api.Host.Services.SeedDemoLotsAsync(Seller, Moderator, TestContext.Current.CancellationToken);

    private static async Task<Dictionary<Guid, Lot>> ReadAllAsync(CatalogApi api) =>
        (await api.Lots.Find(FilterDefinition<Lot>.Empty).ToListAsync(TestContext.Current.CancellationToken))
            .ToDictionary(lot => lot.Id);

    private static string FindDemoFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);

        while (!File.Exists(Path.Combine(folder.FullName, "BidHub.slnx")))
        {
            folder = folder.Parent!;
        }

        return Path.Combine(folder.FullName, "demo", "lots");
    }
}
