using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace BidHub.Messaging;

public static class MessagingExtensions
{
    private const string ConnectionStringName = "RabbitMq";
    private static readonly TimeSpan HealthCheckTimeout = TimeSpan.FromSeconds(3);

    public static IHostApplicationBuilder AddRabbitMq(this IHostApplicationBuilder builder)
    {
        var connectionString = builder.Configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not configured.");
        }

        builder.Services.AddSingleton<IConnectionFactory>(new ConnectionFactory { Uri = new Uri(connectionString) });
        builder.Services.AddSingleton<RabbitMqConnection>();
        builder.Services.AddHealthChecks()
            .AddCheck<RabbitMqHealthCheck>("rabbitmq", timeout: HealthCheckTimeout);

        return builder;
    }
}
