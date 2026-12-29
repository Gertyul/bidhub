using BidHub.Catalog;
using BidHub.Identity;
using BidHub.IntegrationTests.Catalog;
using BidHub.IntegrationTests.Identity;
using Npgsql;
using Testcontainers.MongoDb;
using Testcontainers.PostgreSql;
using Xunit;

[assembly: AssemblyFixture(typeof(CatalogDatabaseFixture))]

namespace BidHub.IntegrationTests.Catalog;

public class CatalogDatabaseFixture : IAsyncLifetime
{
    private const string Template = "bidhub_template";

    public PostgreSqlContainer Postgres { get; } = new PostgreSqlBuilder(StoresFixture.PostgresImage).Build();

    public MongoDbContainer Mongo { get; }

    public CatalogDatabaseFixture()
        : this(new MongoDbBuilder(StoresFixture.MongoImage))
    {
    }

    protected CatalogDatabaseFixture(MongoDbBuilder mongo) => Mongo = mongo.Build();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(Postgres.StartAsync(), Mongo.StartAsync());
        await ExecuteAsync($"CREATE DATABASE {Template}");
        var settings = new Dictionary<string, string> { ["ConnectionStrings:Mongo"] = Mongo.GetConnectionString() };
        await using var api = new IdentityApi(GetConnectionString(Template), settings: settings);
        await api.Services.MigrateIdentityAsync();
        await api.Services.MigrateCatalogAsync();
    }

    public async Task<string> CreateDatabaseAsync()
    {
        var name = $"catalog_{Guid.NewGuid():N}";
        await ExecuteAsync($"CREATE DATABASE {name} TEMPLATE {Template}");

        return GetConnectionString(name);
    }

    public async ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        await Task.WhenAll(Postgres.DisposeAsync().AsTask(), Mongo.DisposeAsync().AsTask());
    }

    private string GetConnectionString(string database) =>
        new NpgsqlConnectionStringBuilder(Postgres.GetConnectionString())
        {
            Database = database,
            Timeout = 5,
            CommandTimeout = 5,
        }.ConnectionString;

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Postgres.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
