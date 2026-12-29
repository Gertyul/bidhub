using System.Net;
using System.Text.Json;
using BidHub.Catalog.Domain;
using BidHub.Contracts;
using BidHub.Identity.Domain;
using BidHub.IntegrationTests.Identity;
using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

public sealed class LotLifecycleTests(CatalogDatabaseFixture stores)
{
    [Fact]
    public async Task Returned_lot_is_corrected_and_approved()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var moderator = api.NewToken(Role.Moderator);
        var returned = await api.CreateLotInAsync(LotStatus.Returned, seller);
        var id = CatalogApi.Id(returned);
        Assert.Equal(JsonValueKind.Null, returned.GetProperty("number").ValueKind);
        Assert.Equal(CatalogApi.Reason, returned.GetProperty("returnReason").GetString());

        api.Host.Time.Advance(TimeSpan.FromSeconds(1));
        using var updated = await api.UpdateAsync(seller, returned);
        var corrected = await CatalogApi.ReadOkAsync(updated);
        Assert.Equal("Returned", CatalogApi.Status(corrected));
        using var submitted = await api.SubmitAsync(seller, corrected);
        Assert.Equal("InReview", CatalogApi.Status(await CatalogApi.ReadOkAsync(submitted)));
        using var stale = await api.ApproveAsync(moderator, id, submission: 1);
        await stale.AssertProblemAsync(HttpStatusCode.Conflict, "lot_already_decided");
        using var approved = await api.ApproveAsync(moderator, id, submission: 2);
        Assert.Equal("Scheduled", CatalogApi.Status(await CatalogApi.ReadOkAsync(approved)));

        var lot = await api.ReadOwnAsync(seller, returned);
        Assert.Equal("Scheduled", CatalogApi.Status(lot));
        Assert.Equal(JsonValueKind.Null, lot.GetProperty("returnReason").ValueKind);
        var audit = await api.QueryAsync(db => db.AuditLog.Where(x => x.SubjectId == id).OrderBy(x => x.OccurredAt).ToListAsync());
        Assert.Equal(["lot.returned", "lot.approved"], audit.Select(x => x.Action));
        Assert.Contains(CatalogApi.Reason, audit[0].Details, StringComparison.Ordinal);
        var message = await api.QueryAsync(db => db.Outbox.SingleAsync());
        var payload = JsonSerializer.Deserialize<LotApproved>(message.Payload, JsonSerializerOptions.Web)!;
        Assert.Equal(nameof(LotApproved), message.Type);
        Assert.Null(message.PublishedAt);
        Assert.Equal(
            (id, lot.GetProperty("number").GetInt32(), 27_500_00L, lot.GetProperty("startsAt").GetDateTimeOffset(), lot.GetProperty("endsAt").GetDateTimeOffset()),
            (payload.LotId, payload.LotNumber, payload.StartPriceCents, payload.StartsAt, payload.EndsAt));
    }

    [Theory]
    [InlineData(nameof(LotStatus.Draft), true)]
    [InlineData(nameof(LotStatus.Returned), true)]
    [InlineData(nameof(LotStatus.InReview), false)]
    [InlineData(nameof(LotStatus.Scheduled), false)]
    public async Task Seller_changes_only_a_draft_or_a_returned_lot(string status, bool isAllowed)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var target = Enum.Parse<LotStatus>(status);
        var forUpdate = await api.CreateLotInAsync(target, seller);
        var forSubmit = await api.CreateLotInAsync(target, seller);
        var forDelete = await api.CreateLotInAsync(target, seller);

        using var update = await api.UpdateAsync(seller, forUpdate);
        using var submit = await api.SubmitAsync(seller, forSubmit);
        using var delete = await api.DeleteAsync(seller, forDelete);

        if (isAllowed)
        {
            Assert.Equal(status, CatalogApi.Status(await CatalogApi.ReadOkAsync(update)));
            Assert.Equal("InReview", CatalogApi.Status(await CatalogApi.ReadOkAsync(submit)));
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
            using var deleted = await api.SendAsync(
                HttpMethod.Get, $"/api/lots/mine/{CatalogApi.Id(forDelete)}", seller);
            await deleted.AssertProblemAsync(HttpStatusCode.NotFound, "lot_not_found");

            return;
        }

        foreach (var (response, lot) in new[] { (update, forUpdate), (submit, forSubmit), (delete, forDelete) })
        {
            await response.AssertProblemAsync(HttpStatusCode.Conflict, "lot_not_editable");
            Assert.Equal(lot.GetRawText(), (await api.ReadOwnAsync(seller, lot)).GetRawText());
        }
    }

    [Theory]
    [InlineData(nameof(LotStatus.Draft), HttpStatusCode.NotFound, "lot_not_found")]
    [InlineData(nameof(LotStatus.Returned), HttpStatusCode.Conflict, "lot_already_decided")]
    [InlineData(nameof(LotStatus.Scheduled), HttpStatusCode.Conflict, "lot_already_decided")]
    public async Task Moderator_decides_only_on_a_lot_in_review(string status, HttpStatusCode expected, string code)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var moderator = api.NewToken(Role.Moderator);
        var lot = await api.CreateLotInAsync(Enum.Parse<LotStatus>(status), seller);
        var decisions = await api.QueryAsync(db => db.Decisions.CountAsync());

        using var approve = await api.ApproveAsync(moderator, CatalogApi.Id(lot));
        using var @return = await api.ReturnAsync(moderator, CatalogApi.Id(lot));

        await approve.AssertProblemAsync(expected, code);
        await @return.AssertProblemAsync(expected, code);
        Assert.Equal(status, CatalogApi.Status(await api.ReadOwnAsync(seller, lot)));
        Assert.Equal(decisions, await api.QueryAsync(db => db.Decisions.CountAsync()));
        Assert.Equal(decisions, await api.QueryAsync(db => db.AuditLog.CountAsync()));
    }

    [Fact]
    public async Task Outdated_window_cannot_change_submit_or_delete()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var outdated = await api.CreateLotAsync(seller);
        using var update = await api.UpdateAsync(seller, outdated);
        var current = await CatalogApi.ReadOkAsync(update);

        using var staleUpdate = await api.UpdateAsync(seller, outdated, "Lost title");
        using var staleSubmit = await api.SubmitAsync(seller, outdated);
        using var staleDelete = await api.DeleteAsync(seller, outdated);

        foreach (var response in new[] { staleUpdate, staleSubmit, staleDelete })
        {
            await response.AssertProblemAsync(HttpStatusCode.Conflict, "lot_changed");
        }

        Assert.Equal(current.GetRawText(), (await api.ReadOwnAsync(seller, outdated)).GetRawText());
    }

    [Fact]
    public async Task Simultaneous_delete_and_submit_have_one_winner()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);

        for (var round = 0; round < 20; round++)
        {
            var lot = await api.CreateReadyLotAsync(seller);
            var delete = api.DeleteAsync(seller, lot);
            var submit = api.SubmitAsync(seller, lot);
            await Task.WhenAll(delete, submit);
            var id = CatalogApi.Id(lot);
            var stored = await api.Lots.Find(x => x.Id == id).SingleOrDefaultAsync(TestContext.Current.CancellationToken);

            if ((await delete).IsSuccessStatusCode)
            {
                Assert.Null(stored);
                await (await submit).AssertProblemAsync(HttpStatusCode.NotFound, "lot_not_found");
            }
            else
            {
                Assert.Equal(LotStatus.InReview, stored?.Status);
                Assert.Equal(HttpStatusCode.OK, (await submit).StatusCode);
                await (await delete).AssertProblemAsync(HttpStatusCode.Conflict, "lot_not_editable");
            }
        }
    }

    [Fact]
    public async Task Lot_cannot_be_approved_after_its_start_time()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var moderator = api.NewToken(Role.Moderator);
        var lot = await api.CreateLotInAsync(LotStatus.InReview, seller);
        api.Host.Time.Advance(TimeSpan.FromDays(1));

        using var approve = await api.ApproveAsync(moderator, CatalogApi.Id(lot));
        using var @return = await api.ReturnAsync(moderator, CatalogApi.Id(lot));

        await approve.AssertProblemAsync(HttpStatusCode.Conflict, "start_time_passed");
        Assert.Equal(HttpStatusCode.OK, @return.StatusCode);
    }
}
