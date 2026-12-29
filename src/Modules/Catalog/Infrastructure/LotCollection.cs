using System.Text.Json;
using BidHub.Catalog.Domain;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace BidHub.Catalog.Infrastructure;

internal sealed class LotCollection
{
    public const string Name = "lots";

    static LotCollection()
    {
        BsonClassMap.TryRegisterClassMap<Lot>(Configure);
        BsonClassMap.TryRegisterClassMap<PublicLot>(Configure);
        BsonClassMap.TryRegisterClassMap<LotPhoto>(Configure);
        BsonClassMap.TryRegisterClassMap<LotPhotoSize>(Configure);
    }

    public LotCollection(IMongoClient client, IOptions<CatalogModuleOptions> options) =>
        Documents = client.GetDatabase(options.Value.MongoDatabase)
            .GetCollection<Lot>(Name)
            .WithWriteConcern(WriteConcern.WMajority.With(journal: true));

    public IMongoCollection<Lot> Documents { get; }

    public Task CreateIndexesAsync(CancellationToken cancellationToken)
    {
        var keys = Builders<Lot>.IndexKeys;
        var status = keys.Ascending(lot => lot.Status);
        var category = keys.Combine(status, keys.Ascending(lot => lot.Category));
        (string Name, IndexKeysDefinition<Lot> Keys)[] sorts =
        [
            ("ends_at", keys.Ascending(lot => lot.EndsAt).Ascending(lot => lot.Id)),
            ("starts_at", keys.Ascending(lot => lot.StartsAt).Ascending(lot => lot.Id)),
            ("scheduled_at", keys.Descending(lot => lot.ScheduledAt).Descending(lot => lot.Id)),
            ("start_price", keys.Ascending(lot => lot.StartPriceCents).Ascending(lot => lot.Id)),
        ];

        CreateIndexModel<Lot>[] indexes =
        [
            .. sorts.Select(sort => Index($"status_{sort.Name}", keys.Combine(status, sort.Keys))),
            .. sorts.Select(sort => Index($"status_category_{sort.Name}", keys.Combine(category, sort.Keys))),
            Index("status_submitted_at", keys.Combine(status, keys.Ascending(lot => lot.SubmittedAt).Ascending(lot => lot.Id))),
            Index("seller_updated_at", keys.Ascending(lot => lot.SellerId).Descending(lot => lot.UpdatedAt).Descending(lot => lot.Id)),
            Index("demo_key", keys.Ascending(lot => lot.DemoKey)),
            Index("status_text", keys.Combine(status, keys.Text(lot => lot.SearchText))),
            Index("status_category_attributes", keys.Combine(category, keys.Wildcard("attributes"))),
        ];

        return Documents.Indexes.CreateManyAsync(indexes, cancellationToken);
    }

    private static CreateIndexModel<Lot> Index(string name, IndexKeysDefinition<Lot> keys) =>
        new(keys, new CreateIndexOptions { Name = name });

    internal static void Configure<T>(BsonClassMap<T> map)
    {
        map.AutoMap();

        foreach (var member in map.DeclaredMemberMaps)
        {
            if (member.MemberName != nameof(Lot.Id))
            {
                member.SetElementName(JsonNamingPolicy.CamelCase.ConvertName(member.MemberName));
            }

            if (FindSerializer(member.MemberType) is { } serializer)
            {
                member.SetSerializer(serializer);
            }
        }
    }

    private static IBsonSerializer? FindSerializer(Type type)
    {
        var time = new DateTimeOffsetSerializer(BsonType.DateTime);

        return type switch
        {
            _ when type == typeof(Guid) => new GuidSerializer(GuidRepresentation.Standard),
            _ when type == typeof(LotStatus) => new EnumSerializer<LotStatus>(BsonType.String),
            _ when type == typeof(PhotoKind) => new EnumSerializer<PhotoKind>(BsonType.String),
            _ when type == typeof(PhotoFileState) => new EnumSerializer<PhotoFileState>(BsonType.String),
            _ when type == typeof(DateTimeOffset) => time,
            _ when type == typeof(DateTimeOffset?) => new NullableSerializer<DateTimeOffset>(time),
            _ => null,
        };
    }
}
