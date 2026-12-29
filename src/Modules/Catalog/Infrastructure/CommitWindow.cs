using MongoDB.Bson;
using MongoDB.Driver;

namespace BidHub.Catalog.Infrastructure;

internal sealed record CommitWindow(DateTime? ClosesAt, TimeSpan Timeout)
{
    public FilterDefinition<T> IsOpen<T>() => ClosesAt is { } closesAt
        ? new BsonDocument("$expr", new BsonDocument("$lt", new BsonArray { "$$NOW", closesAt }))
        : FilterDefinition<T>.Empty;
}
