using System.Text.Json;
using BidHub.Catalog;
using BidHub.Catalog.Domain;
using BidHub.Contracts;
using BidHub.Identity.Domain;
using BidHub.IntegrationTests.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MongoDB.Driver;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

public sealed class LotNumberTests(CatalogDatabaseFixture stores)
{
    [Fact]
    public async Task Lots_approved_at_the_same_time_get_different_numbers()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var moderator = api.NewToken(Role.Moderator);
        var ids = new List<Guid>();

        for (var index = 0; index < 8; index++)
        {
            ids.Add(CatalogApi.Id(await api.CreateLotInAsync(LotStatus.InReview, seller)));
        }

        foreach (var response in await Task.WhenAll(ids.Select(id => api.ApproveAsync(moderator, id))))
        {
            using (response)
            {
                await CatalogApi.ReadOkAsync(response);
            }
        }

        var numbers = new List<int>();

        foreach (var id in ids)
        {
            numbers.Add((await api.ReadAsync($"/api/lots/{id}")).GetProperty("number").GetInt32());
        }

        Assert.Equal(Enumerable.Range(1, 8), numbers.Order());
    }

    [Fact]
    public async Task Decisions_of_the_previous_version_are_still_accepted()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        await api.CreateLotInAsync(LotStatus.Scheduled, api.NewToken(Role.Seller));

        await api.QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO catalog.moderation_decisions
                (id, lot_id, submission, seller_id, moderator_id, outcome, reason, start_price_cents, starts_at,
                 ends_at, decided_at, applied_at, failed_at, attempts, next_attempt_at)
            SELECT gen_random_uuid(), gen_random_uuid(), submission, seller_id, moderator_id, outcome, reason,
                start_price_cents, starts_at, ends_at, decided_at, applied_at, failed_at, attempts, next_attempt_at
            FROM catalog.moderation_decisions
            """,
            TestContext.Current.CancellationToken));

        var numbers = await api.QueryAsync(db => db.Decisions.Select(x => x.LotNumber).OrderBy(x => x).ToListAsync());
        Assert.Equal([1, 2], numbers);
    }

    [Fact]
    public async Task Migration_numbers_lots_approved_earlier()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var first = await api.CreateLotInAsync(LotStatus.Scheduled, seller);
        api.Host.Time.Advance(TimeSpan.FromSeconds(1));
        var second = await api.CreateLotInAsync(LotStatus.Scheduled, seller);
        var returned = await api.CreateLotInAsync(LotStatus.Returned, seller);
        await api.QueryAsync(async db =>
        {
            await db.GetService<IMigrator>().MigrateAsync("InitialCatalog", TestContext.Current.CancellationToken);

            return await db.Database.ExecuteSqlAsync(
                $"UPDATE catalog.outbox SET payload = payload - 'lotNumber'", TestContext.Current.CancellationToken);
        });
        await api.Lots.UpdateManyAsync(
            FilterDefinition<Lot>.Empty,
            Builders<Lot>.Update.Unset(lot => lot.Number),
            cancellationToken: TestContext.Current.CancellationToken);

        api.Host.Time.Advance(TimeSpan.FromMinutes(1));
        await api.Host.Services.MigrateCatalogAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, await ReadNumberAsync(first));
        Assert.Equal(2, await ReadNumberAsync(second));
        Assert.Null((await api.ReadDecisionAsync(CatalogApi.Id(returned))).LotNumber);
        Assert.NotNull((await api.ReadDecisionAsync(CatalogApi.Id(second))).AppliedAt);
        var messages = await api.QueryAsync(db => db.Outbox.OrderBy(x => x.OccurredAt).ToListAsync());
        Assert.Equal(
            [1, 2],
            messages.Select(x => JsonSerializer.Deserialize<LotApproved>(x.Payload, JsonSerializerOptions.Web)!.LotNumber));

        async Task<int> ReadNumberAsync(JsonElement lot) =>
            (await api.ReadAsync($"/api/lots/{CatalogApi.Id(lot)}")).GetProperty("number").GetInt32();
    }
}
