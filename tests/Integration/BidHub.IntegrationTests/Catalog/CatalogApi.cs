using System.Net;
using System.Text.Json;
using BidHub.Catalog;
using BidHub.Catalog.Domain;
using BidHub.Catalog.Infrastructure;
using BidHub.Identity.Application;
using BidHub.Identity.Domain;
using BidHub.IntegrationTests.Identity;
using BidHub.IntegrationTests.Protection;
using BidHub.Worker;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MongoDB.Driver;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

internal sealed class CatalogApi : IAsyncDisposable
{
    public const string Reason = "Please add a photo of the hallmark.";

    private readonly Dictionary<string, string> _stores;

    private CatalogApi(string postgres, string mongo, IInterceptor? interceptor, Dictionary<string, string>? settings)
    {
        _stores = new()
        {
            ["ConnectionStrings:Postgres"] = postgres,
            ["ConnectionStrings:Mongo"] = mongo,
            ["Catalog:MongoDatabase"] = $"catalog_{Guid.NewGuid():N}",
            ["Catalog:DecisionDelivery:PollInterval"] = "00:00:00.1",
            ["Catalog:DecisionDelivery:Timeout"] = "00:00:01",
            ["Catalog:DecisionDelivery:RetryDelay"] = "00:00:00.2",
            ["Catalog:DecisionDelivery:MaximumRetryDelay"] = "00:00:02",
        };
        Host = new IdentityApi(
            postgres,
            settings: new Dictionary<string, string>(_stores)
            {
                ["RateLimiting:ApiPerClientIp:Limit"] = "10000",
                ["RateLimiting:ApiPerClientIp:Period"] = "00:01:00",
                ["Catalog:RateLimits:SearchPerClientIp:Limit"] = "10000",
                ["Catalog:RateLimits:SearchPerClientIp:Period"] = "00:01:00",
            }.Concat(settings ?? []).GroupBy(x => x.Key).ToDictionary(x => x.Key, x => x.Last().Value),
            configureServices: services =>
            {
                if (interceptor is not null)
                {
                    services.ConfigureDbContext<CatalogDbContext>(options => options.AddInterceptors(interceptor));
                }
            });
        Client = Host.CreateApiClient();
    }

    public IdentityApi Host { get; }

    public HttpClient Client { get; }

    public IMongoCollection<Lot> Lots => Host.Services.GetRequiredService<LotCollection>().Documents;

    public static async Task<CatalogApi> StartAsync(
        CatalogDatabaseFixture stores,
        IInterceptor? interceptor = null,
        Dictionary<string, string>? settings = null)
    {
        var api = new CatalogApi(
            await stores.CreateDatabaseAsync(), stores.Mongo.GetConnectionString(), interceptor, settings);
        await api.Host.Services.MigrateCatalogAsync(TestContext.Current.CancellationToken);

        return api;
    }

    public WebApplicationFactory<WorkerAssembly> StartWorker(CollectingLoggerProvider? logs = null)
    {
        var worker = new WorkerHost(_stores, logs);
        worker.CreateClient().Dispose();

        return worker;
    }

    public string NewToken(string role)
    {
        var user = User.Create(IdentityApi.NewEmail(), "Test User", "unused", role, Host.Time.GetUtcNow());

        return Host.Services.GetRequiredService<IAccessTokenIssuer>()
            .Issue(user, Guid.NewGuid(), DateTimeOffset.UtcNow)
            .Value;
    }

    public Dictionary<string, object?> NewLot(string title = "Pearl watch") => new()
    {
        ["title"] = title,
        ["description"] = "A gold case framed in half pearls over blue enamel.",
        ["category"] = "clocks-and-watches",
        ["attributes"] = new Dictionary<string, object?>
        {
            ["type"] = "Pocket watch",
            ["movement"] = "Mechanical",
            ["maker"] = "Unsigned",
            ["year"] = 1790,
            ["working"] = true,
        },
        ["startPriceCents"] = 27_500_00,
        ["startsAt"] = Host.Time.GetUtcNow().AddDays(1),
        ["endsAt"] = Host.Time.GetUtcNow().AddDays(2),
    };

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? token = null, object? body = null) =>
        Client.SendWithTokenAsync(method, path, token, body);

    public async Task<JsonElement> ReadAsync(string path, string? token = null)
    {
        using var response = await SendAsync(HttpMethod.Get, path, token);

        return await ReadOkAsync(response);
    }

    public async Task<JsonElement> CreateLotAsync(string seller, object? body = null)
    {
        using var response = await SendAsync(HttpMethod.Post, "/api/lots", seller, body ?? NewLot());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        return await response.ReadJsonAsync();
    }

    public Task<HttpResponseMessage> SubmitAsync(string seller, JsonElement lot) =>
        SendAsync(HttpMethod.Post, $"/api/lots/{Id(lot)}/submit", seller, new { version = Version(lot) });

    public Task<HttpResponseMessage> UpdateAsync(string seller, JsonElement lot, string title = "Renamed watch")
    {
        var body = NewLot(title);
        body["version"] = Version(lot);

        return SendAsync(HttpMethod.Put, $"/api/lots/{Id(lot)}", seller, body);
    }

    public Task<HttpResponseMessage> DeleteAsync(string seller, JsonElement lot) =>
        SendAsync(HttpMethod.Delete, $"/api/lots/{Id(lot)}?version={Version(lot)}", seller);

    public Task<HttpResponseMessage> ApproveAsync(string moderator, Guid lotId, int submission = 1) =>
        SendAsync(HttpMethod.Post, $"/api/moderation/lots/{lotId}/approve", moderator, new { submission });

    public Task<HttpResponseMessage> ReturnAsync(string moderator, Guid lotId, int submission = 1) =>
        SendAsync(HttpMethod.Post, $"/api/moderation/lots/{lotId}/return", moderator, new { submission, reason = Reason });

    public async Task<JsonElement> CreateLotInAsync(LotStatus status, string seller, object? body = null)
    {
        var lot = await CreateLotAsync(seller, body);

        if (status == LotStatus.Draft)
        {
            return lot;
        }

        using var submitted = await SubmitAsync(seller, lot);
        await ReadOkAsync(submitted);

        if (status != LotStatus.InReview)
        {
            var moderator = NewToken(Role.Moderator);
            using var decided = status == LotStatus.Scheduled
                ? await ApproveAsync(moderator, Id(lot))
                : await ReturnAsync(moderator, Id(lot));
            await ReadOkAsync(decided);
        }

        return await ReadOwnAsync(seller, lot);
    }

    public Task<JsonElement> ReadOwnAsync(string seller, JsonElement lot) =>
        ReadAsync($"/api/lots/mine/{Id(lot)}", seller);

    public async Task<T> QueryAsync<T>(Func<CatalogDbContext, Task<T>> query)
    {
        await using var scope = Host.Services.CreateAsyncScope();

        return await query(scope.ServiceProvider.GetRequiredService<CatalogDbContext>());
    }

    public Task<ModerationDecision> ReadDecisionAsync(Guid lotId) =>
        QueryAsync(db => db.Decisions.AsNoTracking().SingleAsync(x => x.LotId == lotId, TestContext.Current.CancellationToken));

    public Task ForgetDeliveryAsync(Guid lotId) =>
        QueryAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE catalog.moderation_decisions SET applied_at = NULL WHERE lot_id = {lotId}",
            TestContext.Current.CancellationToken));

    public async Task<ModerationDecision> WaitForDecisionAsync(Guid lotId, Func<ModerationDecision, bool> isReached)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            var decision = await ReadDecisionAsync(lotId);

            if (isReached(decision))
            {
                return decision;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException($"The decision on lot {lotId} did not reach the expected state.");
    }

    public static async Task<JsonElement> ReadOkAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.ReadJsonAsync();
    }

    public static Guid Id(JsonElement lot) => lot.GetProperty("id").GetGuid();

    public static long Version(JsonElement lot) => lot.GetProperty("version").GetInt64();

    public static string Status(JsonElement lot) => lot.GetProperty("status").GetString()!;

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Host.DisposeAsync();
    }

    private sealed class WorkerHost(Dictionary<string, string> settings, CollectingLoggerProvider? logs)
        : WebApplicationFactory<WorkerAssembly>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:RabbitMq", "amqp://unused.invalid");

            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            if (logs is not null)
            {
                builder.ConfigureLogging(logging => logging.AddTraceCollector(logs));
            }
        }
    }
}
