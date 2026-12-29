using Testcontainers.MongoDb;
using Testcontainers.PostgreSql;
using Testcontainers.RabbitMq;
using Testcontainers.Redis;
using Xunit;

namespace BidHub.IntegrationTests;

public sealed class StoresFixture : IAsyncLifetime
{
    public const string PostgresImage = "postgres:18.7-alpine";
    public const string MongoImage = "mongo:8.0.40";
    public const string RedisImage = "redis:8.6.10-alpine";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder(PostgresImage).Build();
    private readonly MongoDbContainer _mongo = new MongoDbBuilder(MongoImage).Build();
    private readonly RedisContainer _redis = new RedisBuilder(RedisImage).Build();
    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4.4.2-management-alpine").Build();

    public IReadOnlyDictionary<string, string> Settings => new Dictionary<string, string>
    {
        ["ConnectionStrings:Postgres"] = _postgres.GetConnectionString(),
        ["ConnectionStrings:Mongo"] = _mongo.GetConnectionString(),
        ["ConnectionStrings:Redis"] = _redis.GetConnectionString(),
        ["ConnectionStrings:RabbitMq"] = _rabbitMq.GetConnectionString(),
    };

    public async ValueTask InitializeAsync() =>
        await Task.WhenAll(_postgres.StartAsync(), _mongo.StartAsync(), _redis.StartAsync(), _rabbitMq.StartAsync());

    public async ValueTask DisposeAsync() =>
        await Task.WhenAll(
            _postgres.DisposeAsync().AsTask(),
            _mongo.DisposeAsync().AsTask(),
            _redis.DisposeAsync().AsTask(),
            _rabbitMq.DisposeAsync().AsTask());
}
