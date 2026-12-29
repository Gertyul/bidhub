using MongoDB.Bson;

namespace BidHub.Catalog.Domain;

internal sealed class PublicLot
{
    public required Guid Id { get; init; }

    public required int Number { get; init; }

    public required string Title { get; init; }

    public string? Description { get; init; }

    public required string Category { get; init; }

    public required BsonDocument Attributes { get; init; }

    public LotPhoto[] Photos { get; init; } = [];

    public required long StartPriceCents { get; init; }

    public required DateTimeOffset StartsAt { get; init; }

    public required DateTimeOffset EndsAt { get; init; }
}
