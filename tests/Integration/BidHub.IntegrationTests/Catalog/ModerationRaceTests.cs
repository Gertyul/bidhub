using System.Net;
using BidHub.Catalog.Domain;
using BidHub.Identity.Domain;
using BidHub.IntegrationTests.Identity;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

public sealed class ModerationRaceTests(CatalogDatabaseFixture stores)
{
    [Fact]
    public async Task Two_simultaneous_decisions_have_one_winner()
    {
        using var barrier = new Barrier(2);
        var interceptor = new SaveInterceptor
        {
            BeforeDecision = () => Task.Run(() => Assert.True(barrier.SignalAndWait(TimeSpan.FromSeconds(10)))),
        };
        await using var api = await CatalogApi.StartAsync(stores, interceptor);
        var seller = api.NewToken(Role.Seller);

        for (var round = 0; round < 20; round++)
        {
            var lot = await api.CreateLotInAsync(LotStatus.InReview, seller);
            var id = CatalogApi.Id(lot);
            var approve = api.ApproveAsync(api.NewToken(Role.Moderator), id);
            var @return = api.ReturnAsync(api.NewToken(Role.Moderator), id);
            await Task.WhenAll(approve, @return);

            var isApproved = (await approve).StatusCode == HttpStatusCode.OK;
            var (winner, loser) = isApproved ? (await approve, await @return) : (await @return, await approve);
            Assert.Equal(HttpStatusCode.OK, winner.StatusCode);
            await loser.AssertProblemAsync(HttpStatusCode.Conflict, "lot_already_decided");

            var decision = await api.ReadDecisionAsync(id);
            var audit = await api.QueryAsync(db => db.AuditLog.SingleAsync(x => x.SubjectId == id));
            Assert.Equal(isApproved ? DecisionOutcome.Approved : DecisionOutcome.Returned, decision.Outcome);
            Assert.Equal(isApproved ? "lot.approved" : "lot.returned", audit.Action);
            Assert.Equal(decision.ModeratorId, audit.ActorId);
            Assert.Equal(isApproved, await api.QueryAsync(db => db.Outbox.AnyAsync(x => x.Id == decision.Id)));
            Assert.Equal(isApproved ? "Scheduled" : "Returned", CatalogApi.Status(await api.ReadOwnAsync(seller, lot)));
        }
    }
}
