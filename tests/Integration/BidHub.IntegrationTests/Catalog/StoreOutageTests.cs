using System.Net;
using System.Net.Sockets;
using BidHub.Catalog.Domain;
using BidHub.Identity.Domain;
using BidHub.IntegrationTests.Identity;
using DotNet.Testcontainers.Builders;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MongoDb;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

public sealed class IsolatedStoresFixture() : CatalogDatabaseFixture(
    new MongoDbBuilder(StoresFixture.MongoImage)
        .WithPortBinding(FindFreePort(), MongoDbBuilder.MongoDbPort)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("sh", "-c", Ping)))
{
    private const string Ping =
        "mongosh --quiet --host $HOSTNAME --eval 'quit(db.adminCommand({ ping: 1 }).ok ? 0 : 1)'";

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();

        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}

public sealed class StoreOutageTests(IsolatedStoresFixture stores) : IClassFixture<IsolatedStoresFixture>
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Decision_survives_a_mongo_outage_right_after_the_commit(bool isApproval)
    {
        var interceptor = new SaveInterceptor { AfterDecision = () => stores.Mongo.StopAsync() };
        await using var api = await CatalogApi.StartAsync(stores, interceptor);
        var seller = api.NewToken(Role.Seller);
        var moderator = api.NewToken(Role.Moderator);
        var lot = await api.CreateLotInAsync(LotStatus.InReview, seller);
        var id = CatalogApi.Id(lot);

        using var decided = isApproval ? await api.ApproveAsync(moderator, id) : await api.ReturnAsync(moderator, id);
        var pending = await api.ReadDecisionAsync(id);
        await stores.Mongo.StartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, decided.StatusCode);
        Assert.Null(pending.AppliedAt);
        Assert.Equal("InReview", CatalogApi.Status(await api.ReadOwnAsync(seller, lot)));
        using var repeated = await api.ApproveAsync(api.NewToken(Role.Moderator), id);
        await repeated.AssertProblemAsync(HttpStatusCode.Conflict, "lot_already_decided");
        using var deleted = await api.DeleteAsync(seller, lot);
        await deleted.AssertProblemAsync(HttpStatusCode.Conflict, "lot_not_editable");

        await using var worker = api.StartWorker();
        await api.WaitForDecisionAsync(id, decision => decision.AppliedAt is not null);

        Assert.Equal(isApproval ? "Scheduled" : "Returned", CatalogApi.Status(await api.ReadOwnAsync(seller, lot)));
        Assert.Equal(1, await api.QueryAsync(db => db.AuditLog.CountAsync()));
        Assert.Equal(isApproval ? 1 : 0, await api.QueryAsync(db => db.Outbox.CountAsync()));
    }

    [Fact]
    public async Task Postgres_outage_before_the_commit_changes_nothing()
    {
        var isDown = false;
        var interceptor = new SaveInterceptor
        {
            BeforeDecision = async () =>
            {
                if (!isDown)
                {
                    isDown = true;
                    await stores.Postgres.PauseAsync();
                }
            },
        };
        await using var api = await CatalogApi.StartAsync(stores, interceptor);
        var seller = api.NewToken(Role.Seller);
        var moderator = api.NewToken(Role.Moderator);
        var lot = await api.CreateLotInAsync(LotStatus.InReview, seller);

        using var failed = await api.ApproveAsync(moderator, CatalogApi.Id(lot));
        await stores.Postgres.UnpauseAsync(TestContext.Current.CancellationToken);

        await failed.AssertProblemAsync(HttpStatusCode.InternalServerError, "internal_error");
        Assert.Equal("InReview", CatalogApi.Status(await api.ReadOwnAsync(seller, lot)));
        Assert.Equal(0, await api.QueryAsync(db => db.Decisions.CountAsync()));
        Assert.Equal(0, await api.QueryAsync(db => db.AuditLog.CountAsync()));
        Assert.Equal(0, await api.QueryAsync(db => db.Outbox.CountAsync()));

        using var repeated = await api.ApproveAsync(moderator, CatalogApi.Id(lot));
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        Assert.Equal("Scheduled", CatalogApi.Status(await api.ReadOwnAsync(seller, lot)));
    }

    [Fact]
    public async Task Mongo_outage_during_an_upload_leaves_no_broken_photo()
    {
        var hook = new PhotoStorageHook();
        await using var api = await CatalogApi.StartAsync(
            stores,
            settings: new()
            {
                ["Catalog:Photos:CheckDelay"] = "00:00:02",
                ["Catalog:Photos:CommitTimeout"] = "00:00:00.5",
            },
            configureServices: hook.Install);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateLotAsync(seller);
        hook.BeforeWrite = async _ =>
        {
            hook.BeforeWrite = _ => Task.CompletedTask;
            await stores.Mongo.StopAsync();
        };

        using var failed = await api.UploadAsync(seller, lot, TestPhotos.Small);
        await stores.Mongo.StartAsync(TestContext.Current.CancellationToken);

        await failed.AssertProblemAsync(HttpStatusCode.InternalServerError, "internal_error");
        Assert.Single(api.ReadStoredPhotoIds());
        Assert.Empty(CatalogApi.PhotoIds(await api.ReadOwnAsync(seller, lot)));

        await using var worker = api.StartWorker();

        for (var attempt = 0; attempt < 200 && api.ReadStoredPhotoIds().Length > 0; attempt++)
        {
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        Assert.Empty(api.ReadStoredPhotoIds());
        Assert.Empty(CatalogApi.PhotoIds(await api.ReadOwnAsync(seller, lot)));
    }
}
