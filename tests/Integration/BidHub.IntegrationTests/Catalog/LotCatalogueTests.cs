using System.Net;
using System.Text.Json;
using BidHub.Catalog.Application;
using BidHub.Catalog.Domain;
using BidHub.Catalog.Infrastructure;
using BidHub.Identity.Domain;
using BidHub.IntegrationTests.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

public sealed class LotCatalogueTests(CatalogDatabaseFixture stores)
{
    [Fact]
    public async Task Public_answers_contain_only_public_fields()
    {
        string[] common = ["attributes", "category", "endsAt", "id", "number", "startPriceCents", "startsAt", "title"];
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var returned = await api.CreateLotInAsync(LotStatus.Returned, seller);
        using var submitted = await api.SubmitAsync(seller, returned);
        await CatalogApi.ReadOkAsync(submitted);
        using var approved = await api.ApproveAsync(api.NewToken(Role.Moderator), CatalogApi.Id(returned), submission: 2);
        await CatalogApi.ReadOkAsync(approved);

        var details = await api.ReadAsync($"/api/lots/{CatalogApi.Id(returned)}");
        var list = await api.ReadAsync("/api/lots");

        Assert.Equal([.. common.Append("description").Append("photos").Order(StringComparer.Ordinal)], ReadNames(details));
        Assert.Equal(["categories", "items", "page", "pageSize", "total"], ReadNames(list));
        Assert.Equal(
            [.. common.Append("photo").Order(StringComparer.Ordinal)],
            ReadNames(Assert.Single(list.GetProperty("items").EnumerateArray())));
    }

    [Fact]
    public async Task Filters_search_and_sorting_select_the_right_lots()
    {
        await using var api = await StartWithLotsAsync();
        (string Query, string[] Titles)[] cases =
        [
            ("", ["Pearl watch", "Mantel clock", "Celadon vase", "Cloisonné teapot"]),
            ("sort=startingSoon", ["Pearl watch", "Mantel clock", "Celadon vase", "Cloisonné teapot"]),
            ("sort=newest", ["Cloisonné teapot", "Celadon vase", "Mantel clock", "Pearl watch"]),
            ("sort=priceAsc", ["Celadon vase", "Pearl watch", "Cloisonné teapot", "Mantel clock"]),
            ("sort=priceDesc", ["Mantel clock", "Cloisonné teapot", "Pearl watch", "Celadon vase"]),
            ("category=ceramics", ["Celadon vase", "Cloisonné teapot"]),
            ("minPriceCents=20000&maxPriceCents=30000", ["Pearl watch", "Cloisonné teapot"]),
            ("category=clocks-and-watches&attributes.type=Mantel clock", ["Mantel clock"]),
            ("category=clocks-and-watches&attributes.working=true", ["Pearl watch"]),
            ("category=clocks-and-watches&attributes.year.from=1780&attributes.year.to=1789", ["Mantel clock"]),
            ("category=ceramics&attributes.year=1890&attributes.origin=Moscow", ["Cloisonné teapot"]),
            ("search=pearl", ["Pearl watch"]),
            ("search=cloisonne", ["Cloisonné teapot"]),
            ("search=CLOISONN%C3%89 tulips", ["Cloisonné teapot"]),
            ("search=marble clock", ["Mantel clock"]),
            ("search=marble pearl", []),
            ("search=jingdezhen", ["Celadon vase"]),
            ("search=mechanical eagle", ["Mantel clock"]),
            ("search=clock&category=ceramics", []),
        ];

        foreach (var (query, titles) in cases)
        {
            var list = await api.ReadAsync($"/api/lots?{query}");

            Assert.True(
                titles.SequenceEqual(ReadTitles(list)),
                $"'{query}' returned {string.Join(", ", ReadTitles(list))}");
            Assert.Equal(titles.Length, list.GetProperty("total").GetInt32());
        }

        var startsFrom = Uri.EscapeDataString(api.Host.Time.GetUtcNow().AddDays(2.5).ToString("O"));
        Assert.Equal(
            ["Celadon vase", "Cloisonné teapot"],
            ReadTitles(await api.ReadAsync($"/api/lots?startsFrom={startsFrom}")));
    }

    [Fact]
    public async Task Category_counts_match_the_lots_that_the_category_opens()
    {
        await using var api = await StartWithLotsAsync();

        foreach (var filter in new[]
        {
            "",
            "search=clock",
            "minPriceCents=20000&maxPriceCents=30000",
            "category=ceramics&attributes.origin=Moscow",
            "category=clocks-and-watches&search=pearl",
        })
        {
            var list = await api.ReadAsync($"/api/lots?{filter}");
            var counts = list.GetProperty("categories").EnumerateArray().ToArray();
            Assert.Equal(Categories.All.Select(category => category.Key), counts.Select(ReadKey));
            var others = filter.Split('&').Where(part =>
                !part.StartsWith("category", StringComparison.Ordinal)
                && !part.StartsWith("attributes", StringComparison.Ordinal));

            foreach (var count in counts)
            {
                var isSelected = filter.Contains($"category={ReadKey(count)}", StringComparison.Ordinal);
                var opened = await api.ReadAsync(
                    $"/api/lots?{(isSelected ? filter : string.Join('&', others.Append($"category={ReadKey(count)}")))}");
                Assert.Equal(opened.GetProperty("total").GetInt64(), count.GetProperty("count").GetInt64());
            }
        }

        static string ReadKey(JsonElement count) => count.GetProperty("key").GetString()!;
    }

    [Fact]
    public async Task Started_lot_leaves_the_catalogue_and_keeps_its_page()
    {
        await using var api = await StartWithLotsAsync();
        var first = (await api.ReadAsync("/api/lots?sort=startingSoon")).GetProperty("items")[0];
        api.Host.Time.Advance(first.GetProperty("startsAt").GetDateTimeOffset() - api.Host.Time.GetUtcNow());

        var list = await api.ReadAsync("/api/lots");

        Assert.Equal(["Mantel clock", "Celadon vase", "Cloisonné teapot"], ReadTitles(list));
        Assert.Equal(3, list.GetProperty("categories").EnumerateArray().Sum(x => x.GetProperty("count").GetInt32()));
        Assert.Equal(
            "Pearl watch",
            (await api.ReadAsync($"/api/lots/{CatalogApi.Id(first)}")).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Pages_do_not_repeat_or_lose_lots_with_equal_prices()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        await AddScheduledLotsAsync(api, 25);
        var ids = new List<Guid>();

        for (var page = 1; page <= 4; page++)
        {
            var list = await api.ReadAsync($"/api/lots?sort=priceAsc&pageSize=10&page={page}");
            Assert.Equal(25, list.GetProperty("total").GetInt32());
            ids.AddRange(list.GetProperty("items").EnumerateArray().Select(CatalogApi.Id));
        }

        Assert.Equal(25, ids.Count);
        Assert.Equal(25, ids.Distinct().Count());
    }

    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("pageSize=49", "pageSize")]
    [InlineData("sort=1", "sort")]
    [InlineData("category=cars", "category")]
    [InlineData("status=Draft", "status")]
    [InlineData("minPriceCents[$gt]=0", "minPriceCents[$gt]")]
    [InlineData("minPriceCents=1&minPriceCents=2", "minPriceCents")]
    [InlineData("search=%24%7B%7D", "search")]
    [InlineData("startsFrom=soon", "startsFrom")]
    [InlineData("attributes.year=1790", "attributes.year")]
    [InlineData("category=ceramics&attributes.type[$ne]=Vase", "attributes.type[$ne]")]
    [InlineData("category=ceramics&attributes.type=%7B%22%24ne%22%3A1%7D", "attributes.type")]
    [InlineData("category=ceramics&attributes.$where=1", "attributes.$where")]
    public async Task Unknown_or_invalid_filter_is_rejected(string query, string field)
    {
        await using var api = await CatalogApi.StartAsync(stores);

        using var response = await api.SendAsync(HttpMethod.Get, $"/api/lots?{query}");

        var problem = await response.AssertProblemAsync(HttpStatusCode.BadRequest, "validation_failed");
        Assert.Equal([field], ReadNames(problem.GetProperty("errors")));
    }

    [Fact]
    public async Task Operators_in_a_text_filter_are_plain_text()
    {
        await using var api = await StartWithLotsAsync();

        foreach (var value in new[] { "{\"$ne\":null}", "$ne", "' || '1'=='1" })
        {
            var list = await api.ReadAsync($"/api/lots?category=ceramics&attributes.origin={Uri.EscapeDataString(value)}");
            Assert.Equal(0, list.GetProperty("total").GetInt32());
        }
    }

    [Theory]
    [InlineData("", "status_ends_at")]
    [InlineData("sort=startingSoon", "status_starts_at")]
    [InlineData("sort=newest", "status_scheduled_at")]
    [InlineData("sort=priceDesc", "status_start_price")]
    [InlineData("category=ceramics", "status_category_ends_at")]
    [InlineData("category=ceramics&sort=newest", "status_category_scheduled_at")]
    [InlineData("category=ceramics&sort=priceAsc&minPriceCents=100", "status_category_start_price")]
    [InlineData("category=ceramics&attributes.origin=Moscow", "status_category_attributes")]
    [InlineData("search=pearl", "status_text")]
    public async Task Catalogue_query_uses_its_index(string query, string index)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        await AddScheduledLotsAsync(api, 500);
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString($"?{query}");
        var search = (await LotSearchQuery.BindAsync(context))!;
        Assert.Empty(search.Failures);
        var store = api.Host.Services.GetRequiredService<LotStore>();
        var command = store.BuildSearch(LotStore.BuildFilter(search, api.Host.Time.GetUtcNow()), search.Sort).Limit(24);

        var plan = await ExplainAsync(api, command);

        Assert.Contains($"\"indexName\" : \"{index}\"", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("COLLSCAN", plan, StringComparison.Ordinal);
    }

    private static async Task<string> ExplainAsync(CatalogApi api, IFindFluent<Lot, Lot> find)
    {
        var serializers = MongoDB.Bson.Serialization.BsonSerializer.SerializerRegistry;
        var arguments = new RenderArgs<Lot>(serializers.GetSerializer<Lot>(), serializers);
        var command = new BsonDocument
        {
            ["explain"] = new BsonDocument
            {
                ["find"] = LotCollection.Name,
                ["filter"] = find.Filter.Render(arguments),
                ["sort"] = find.Options.Sort.Render(arguments),
                ["limit"] = find.Options.Limit,
            },
            ["verbosity"] = "queryPlanner",
        };
        var result = await api.Lots.Database.RunCommandAsync<RawBsonDocument>(
            command, cancellationToken: TestContext.Current.CancellationToken);

        return result["queryPlanner"].AsBsonDocument["winningPlan"].ToJson();
    }

    private async Task<CatalogApi> StartWithLotsAsync()
    {
        var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        (string Title, string Description, string Category, object Attributes, int Dollars)[] lots =
        [
            ("Pearl watch", "Gold and enamel.", "clocks-and-watches",
                new { type = "Pocket watch", movement = "Mechanical", year = 1790, working = true }, 200),
            ("Mantel clock", "An eagle between marble columns.", "clocks-and-watches",
                new { type = "Mantel clock", movement = "Mechanical", year = 1785, working = false }, 400),
            ("Celadon vase", "Two dragon handles.", "ceramics",
                new { type = "Vase", origin = "Jingdezhen", year = 1730 }, 100),
            ("Cloisonné teapot", "Irises and tulips.", "ceramics",
                new { type = "Teaware", origin = "Moscow", year = 1890 }, 300),
        ];

        foreach (var (index, lot) in lots.Index())
        {
            var body = api.NewLot(lot.Title);
            body["description"] = lot.Description;
            body["category"] = lot.Category;
            body["attributes"] = lot.Attributes;
            body["startPriceCents"] = lot.Dollars * 100;
            body["startsAt"] = api.Host.Time.GetUtcNow().AddDays(index + 1);
            body["endsAt"] = api.Host.Time.GetUtcNow().AddDays(index + 2);
            await api.CreateLotInAsync(LotStatus.Scheduled, seller, body);
            api.Host.Time.Advance(TimeSpan.FromSeconds(1));
        }

        await api.CreateLotInAsync(LotStatus.Draft, seller, api.NewLot("Hidden pearl draft"));

        return api;
    }

    private static Task AddScheduledLotsAsync(CatalogApi api, int count)
    {
        var now = api.Host.Time.GetUtcNow();
        var lots = Enumerable.Range(0, count).Select(index => new Lot
        {
            Id = Guid.CreateVersion7(now.AddMilliseconds(index)),
            Number = index + 1,
            SellerId = Guid.NewGuid(),
            Status = index % 5 == 4 && count > 100 ? LotStatus.Draft : LotStatus.Scheduled,
            Version = 1,
            Submission = 1,
            Title = index % 50 == 0 ? $"Pearl lot {index}" : $"Lot {index}",
            Description = "One of many.",
            SearchText = index % 50 == 0 ? $"pearl lot {index}" : $"lot {index}",
            Category = index % 2 == 0 ? "ceramics" : "glass",
            Attributes = new BsonDocument("origin", index % 50 == 0 ? "Moscow" : $"Origin {index}"),
            StartPriceCents = count > 100 ? (index + 1) * 100 : 100,
            StartsAt = now.AddDays(1),
            EndsAt = now.AddDays(2).AddMinutes(index),
            ScheduledAt = now.AddSeconds(index),
            CreatedAt = now,
            UpdatedAt = now,
        });

        return api.Lots.InsertManyAsync(lots, cancellationToken: TestContext.Current.CancellationToken);
    }

    private static string[] ReadNames(JsonElement element) =>
        [.. element.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal)];

    private static string[] ReadTitles(JsonElement list) =>
        [.. list.GetProperty("items").EnumerateArray().Select(lot => lot.GetProperty("title").GetString()!)];
}
