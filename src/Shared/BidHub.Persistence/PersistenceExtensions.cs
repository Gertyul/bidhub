using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using MongoDB.Driver;
using Npgsql;
using StackExchange.Redis;

namespace BidHub.Persistence;

public static class PersistenceExtensions
{
    private static readonly TimeSpan HealthCheckTimeout = TimeSpan.FromSeconds(3);

    public static IHostApplicationBuilder AddPostgres(this IHostApplicationBuilder builder)
    {
        var connectionString = GetRequiredConnectionString(builder.Configuration, "Postgres");

        builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
        builder.Services.AddHealthChecks()
            .AddCheck<PostgresHealthCheck>("postgres", timeout: HealthCheckTimeout);

        return builder;
    }

    public static IHostApplicationBuilder AddMongo(this IHostApplicationBuilder builder)
    {
        var connectionString = GetRequiredConnectionString(builder.Configuration, "Mongo");

        builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(connectionString));
        builder.Services.AddHealthChecks()
            .AddCheck<MongoHealthCheck>("mongo", timeout: HealthCheckTimeout);

        return builder;
    }

    public static IHostApplicationBuilder AddRedis(
        this IHostApplicationBuilder builder,
        HealthStatus failureStatus = HealthStatus.Unhealthy)
    {
        var options = ConfigurationOptions.Parse(GetRequiredConnectionString(builder.Configuration, "Redis"));
        options.AbortOnConnectFail = false;

        builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(options));
        builder.Services.AddHealthChecks()
            .AddCheck<RedisHealthCheck>("redis", failureStatus, timeout: HealthCheckTimeout);

        return builder;
    }

    private static string GetRequiredConnectionString(IConfiguration configuration, string name)
    {
        var connectionString = configuration.GetConnectionString(name);

        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new InvalidOperationException($"Connection string '{name}' is not configured.")
            : connectionString;
    }
}
