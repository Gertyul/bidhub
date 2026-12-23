using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace BidHub.Messaging;

internal sealed class RabbitMqHealthCheck(RabbitMqConnection rabbitMq) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var connection = await rabbitMq.GetAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        return HealthCheckResult.Healthy();
    }
}
