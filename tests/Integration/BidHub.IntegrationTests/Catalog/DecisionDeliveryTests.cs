using System.Net;
using BidHub.Catalog.Domain;
using BidHub.Identity.Domain;
using BidHub.IntegrationTests.Protection;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

public sealed class DecisionDeliveryTests(CatalogDatabaseFixture stores)
{
    [Fact]
    public async Task Broken_decision_does_not_block_the_next_one()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var moderator = api.NewToken(Role.Moderator);
        var broken = await api.CreateLotInAsync(LotStatus.InReview, seller);
        var next = await api.CreateLotInAsync(LotStatus.InReview, seller);
        await SetValidatorAsync(api, Builders<Lot>.Filter.Ne(x => x.Status, LotStatus.Scheduled));
        using var first = await api.ApproveAsync(moderator, CatalogApi.Id(broken));
        using var second = await api.ApproveAsync(moderator, CatalogApi.Id(next));
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (first.StatusCode, second.StatusCode));
        Assert.Null((await api.ReadDecisionAsync(CatalogApi.Id(next))).AppliedAt);
        var brokenId = CatalogApi.Id(broken);
        await SetValidatorAsync(
            api,
            Builders<Lot>.Filter.Ne(x => x.Id, brokenId) | Builders<Lot>.Filter.Ne(x => x.Status, LotStatus.Scheduled));

        using var logs = new CollectingLoggerProvider();
        await using var worker = api.StartWorker(logs);
        await api.WaitForDecisionAsync(CatalogApi.Id(next), decision => decision.AppliedAt is not null);
        var early = await api.WaitForDecisionAsync(brokenId, decision => decision.Attempts >= 1);
        var late = await api.WaitForDecisionAsync(brokenId, decision => decision.Attempts >= early.Attempts + 2);

        Assert.Equal("Scheduled", CatalogApi.Status(await api.ReadOwnAsync(seller, next)));
        Assert.Equal("InReview", CatalogApi.Status(await api.ReadOwnAsync(seller, broken)));
        Assert.Null(late.AppliedAt);
        Assert.Null(late.FailedAt);
        Assert.Contains(logs.Messages, message =>
            message.Contains($"Decision {late.Id} was not applied to lot {brokenId}", StringComparison.Ordinal));

        await SetValidatorAsync(api, Builders<Lot>.Filter.Empty);
        await api.WaitForDecisionAsync(brokenId, decision => decision.AppliedAt is not null);
        Assert.Equal("Scheduled", CatalogApi.Status(await api.ReadOwnAsync(seller, broken)));
    }

    [Fact]
    public void Pause_doubles_up_to_the_maximum()
    {
        var now = DateTimeOffset.UnixEpoch;
        var decision = new ModerationDecision
        {
            Id = Guid.NewGuid(),
            LotId = Guid.NewGuid(),
            Submission = 1,
            SellerId = Guid.NewGuid(),
            ModeratorId = Guid.NewGuid(),
            Outcome = DecisionOutcome.Approved,
            StartPriceCents = 100,
            StartsAt = now,
            EndsAt = now,
            DecidedAt = now,
            NextAttemptAt = now,
        };

        var pauses = Enumerable.Range(0, 100).Select(_ =>
        {
            decision.Postpone(now, TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(5));

            return (decision.NextAttemptAt - now).TotalSeconds;
        }).ToArray();

        Assert.Equal([5, 10, 20, 40, 80, 160, 300, 300], pauses[..8]);
        Assert.Equal(300, pauses[^1]);
    }

    [Fact]
    public async Task Missing_lot_is_expected_after_a_return_and_fails_after_an_approval()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var returned = await api.CreateLotInAsync(LotStatus.Returned, seller);
        var approved = await api.CreateLotInAsync(LotStatus.Scheduled, seller);
        var (returnedId, approvedId) = (CatalogApi.Id(returned), CatalogApi.Id(approved));
        using var deleted = await api.DeleteAsync(seller, returned);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        await api.Lots.DeleteOneAsync(x => x.Id == approvedId, TestContext.Current.CancellationToken);
        await api.ForgetDeliveryAsync(returnedId);
        await api.ForgetDeliveryAsync(approvedId);

        using var logs = new CollectingLoggerProvider();
        await using var worker = api.StartWorker(logs);
        var closed = await api.WaitForDecisionAsync(returnedId, decision => decision.AppliedAt is not null);
        var failed = await api.WaitForDecisionAsync(approvedId, decision => decision.FailedAt is not null);
        await Task.Delay(1000, TestContext.Current.CancellationToken);

        Assert.Null(closed.FailedAt);
        Assert.Null(failed.AppliedAt);
        Assert.Equal(failed.FailedAt, (await api.ReadDecisionAsync(approvedId)).FailedAt);
        Assert.Single(logs.Messages, message =>
            message.Contains($"Approved lot {approvedId} is missing", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Repeated_delivery_does_not_touch_a_new_submission()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var returned = await api.CreateLotInAsync(LotStatus.Returned, seller);
        using var submitted = await api.SubmitAsync(seller, returned);
        var expected = await CatalogApi.ReadOkAsync(submitted);
        await api.ForgetDeliveryAsync(CatalogApi.Id(returned));

        await using var worker = api.StartWorker();
        await api.WaitForDecisionAsync(CatalogApi.Id(returned), decision => decision.AppliedAt is not null);

        Assert.Equal(expected.GetRawText(), (await api.ReadOwnAsync(seller, returned)).GetRawText());
    }

    private static Task SetValidatorAsync(CatalogApi api, FilterDefinition<Lot> filter)
    {
        var serializers = MongoDB.Bson.Serialization.BsonSerializer.SerializerRegistry;
        var command = new BsonDocument
        {
            ["collMod"] = "lots",
            ["validator"] = filter.Render(new RenderArgs<Lot>(serializers.GetSerializer<Lot>(), serializers)),
        };

        return api.Lots.Database.RunCommandAsync<BsonDocument>(
            command, cancellationToken: TestContext.Current.CancellationToken);
    }
}
