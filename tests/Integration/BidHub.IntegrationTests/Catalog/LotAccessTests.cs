using System.Net;
using BidHub.Catalog.Domain;
using BidHub.Identity.Domain;
using BidHub.IntegrationTests.Identity;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

public sealed class LotAccessTests(CatalogDatabaseFixture stores)
{
    private const string SomeLot = "0198f000-0000-7000-8000-000000000000";

    [Fact]
    public async Task Endpoints_admit_only_their_role()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        (HttpMethod Method, string Path, string Role)[] endpoints =
        [
            (HttpMethod.Get, "/api/lots/mine", Role.Seller),
            (HttpMethod.Get, $"/api/lots/mine/{SomeLot}", Role.Seller),
            (HttpMethod.Post, "/api/lots", Role.Seller),
            (HttpMethod.Put, $"/api/lots/{SomeLot}", Role.Seller),
            (HttpMethod.Delete, $"/api/lots/{SomeLot}?version=1", Role.Seller),
            (HttpMethod.Post, $"/api/lots/{SomeLot}/submit", Role.Seller),
            (HttpMethod.Post, $"/api/lots/{SomeLot}/photos", Role.Seller),
            (HttpMethod.Put, $"/api/lots/{SomeLot}/photos/order", Role.Seller),
            (HttpMethod.Delete, $"/api/lots/{SomeLot}/photos/{SomeLot}?version=1", Role.Seller),
            (HttpMethod.Get, $"/api/lots/mine/{SomeLot}/photos/{SomeLot}/320", Role.Seller),
            (HttpMethod.Get, $"/api/moderation/lots/{SomeLot}/photos/{SomeLot}/320", Role.Moderator),
            (HttpMethod.Get, "/api/moderation/lots", Role.Moderator),
            (HttpMethod.Get, $"/api/moderation/lots/{SomeLot}", Role.Moderator),
            (HttpMethod.Post, $"/api/moderation/lots/{SomeLot}/approve", Role.Moderator),
            (HttpMethod.Post, $"/api/moderation/lots/{SomeLot}/return", Role.Moderator),
        ];

        foreach (var (method, path, allowedRole) in endpoints)
        {
            using var guest = await api.SendAsync(method, path);
            await guest.AssertProblemAsync(HttpStatusCode.Unauthorized, "unauthorized");

            foreach (var role in new[] { Role.Buyer, Role.Seller, Role.Moderator, Role.Manager })
            {
                using var response = await api.SendAsync(method, path, api.NewToken(role));

                Assert.True(
                    (response.StatusCode == HttpStatusCode.Forbidden) == (role != allowedRole),
                    $"{role} got {response.StatusCode} from {method} {path}");
            }
        }
    }

    [Theory]
    [InlineData(nameof(LotStatus.Draft))]
    [InlineData(nameof(LotStatus.InReview))]
    [InlineData(nameof(LotStatus.Returned))]
    public async Task Unpublished_lot_is_hidden_from_everyone_but_its_owner(string status)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var owner = api.NewToken(Role.Seller);
        var stranger = api.NewToken(Role.Seller);
        var lot = await api.CreateLotInAsync(Enum.Parse<LotStatus>(status), owner);
        var id = CatalogApi.Id(lot);

        foreach (var token in new[] { null, owner, stranger, api.NewToken(Role.Moderator) })
        {
            using var response = await api.SendAsync(HttpMethod.Get, $"/api/lots/{id}", token);
            await response.AssertProblemAsync(HttpStatusCode.NotFound, "lot_not_found");
        }

        using var read = await api.SendAsync(HttpMethod.Get, $"/api/lots/mine/{id}", stranger);
        using var update = await api.UpdateAsync(stranger, lot);
        using var submit = await api.SubmitAsync(stranger, lot);
        using var delete = await api.DeleteAsync(stranger, lot);

        foreach (var response in new[] { read, update, submit, delete })
        {
            await response.AssertProblemAsync(HttpStatusCode.NotFound, "lot_not_found");
        }

        Assert.Equal(0, (await api.ReadAsync("/api/lots")).GetProperty("total").GetInt32());
        Assert.Equal(0, (await api.ReadAsync("/api/lots/mine", stranger)).GetProperty("total").GetInt32());
        Assert.Equal(status, CatalogApi.Status(await api.ReadOwnAsync(owner, lot)));
    }

    [Theory]
    [InlineData(nameof(LotStatus.Draft), HttpStatusCode.NotFound)]
    [InlineData(nameof(LotStatus.InReview), HttpStatusCode.OK)]
    [InlineData(nameof(LotStatus.Returned), HttpStatusCode.NotFound)]
    public async Task Moderator_sees_only_lots_in_review(string status, HttpStatusCode expected)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var moderator = api.NewToken(Role.Moderator);
        var lot = await api.CreateLotInAsync(Enum.Parse<LotStatus>(status), api.NewToken(Role.Seller));

        using var response = await api.SendAsync(
            HttpMethod.Get, $"/api/moderation/lots/{CatalogApi.Id(lot)}", moderator);
        var queue = await api.ReadAsync("/api/moderation/lots", moderator);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(expected == HttpStatusCode.OK ? 1 : 0, queue.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Moderator_cannot_decide_on_their_own_lot()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var email = await api.Host.CreateUserAsync(Role.Moderator);
        using var enabled = await api.SendAsync(
            HttpMethod.Put, "/api/auth/me/roles/seller", await api.Client.LoginForAccessTokenAsync(email));
        await CatalogApi.ReadOkAsync(enabled);
        var token = await api.Client.LoginForAccessTokenAsync(email);
        var lot = await api.CreateLotInAsync(LotStatus.InReview, token);

        using var approve = await api.ApproveAsync(token, CatalogApi.Id(lot));
        using var @return = await api.ReturnAsync(token, CatalogApi.Id(lot));

        await approve.AssertProblemAsync(HttpStatusCode.Forbidden, "own_lot");
        await @return.AssertProblemAsync(HttpStatusCode.Forbidden, "own_lot");
        Assert.Equal("InReview", CatalogApi.Status(await api.ReadOwnAsync(token, lot)));
    }
}
