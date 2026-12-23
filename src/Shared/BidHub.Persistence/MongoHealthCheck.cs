using Microsoft.Extensions.Diagnostics.HealthChecks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace BidHub.Persistence;

internal sealed class MongoHealthCheck(IMongoClient client) : IHealthCheck
{
    private static readonly BsonDocument Ping = new("ping", 1);

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        await client.GetDatabase("admin")
            .RunCommandAsync<BsonDocument>(Ping, cancellationToken: cancellationToken);

        return HealthCheckResult.Healthy();
    }
}
