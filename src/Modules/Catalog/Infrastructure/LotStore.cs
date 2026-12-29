using BidHub.Catalog.Application;
using BidHub.Catalog.Domain;
using MongoDB.Bson;
using MongoDB.Driver;

namespace BidHub.Catalog.Infrastructure;

internal sealed record LotContent(
    string Title,
    string? Description,
    string Category,
    BsonDocument Attributes,
    long? StartPriceCents,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt);

internal enum DecisionDeliveryResult
{
    Applied,
    LotMissing,
}

internal sealed class LotStore(LotCollection collection)
{
    private static readonly FilterDefinitionBuilder<Lot> Filter = Builders<Lot>.Filter;
    private static readonly UpdateDefinitionBuilder<Lot> Update = Builders<Lot>.Update;
    private static readonly FindOneAndUpdateOptions<Lot> ReturnUpdated = new() { ReturnDocument = ReturnDocument.After };

    private static readonly ProjectionDefinition<Lot> SummaryFields = Builders<Lot>.Projection
        .Include(lot => lot.Title)
        .Include(lot => lot.Category)
        .Include(lot => lot.Attributes)
        .Include(lot => lot.StartPriceCents)
        .Include(lot => lot.StartsAt)
        .Include(lot => lot.EndsAt);

    private static readonly ProjectionDefinition<Lot> DetailsFields = SummaryFields.Include(lot => lot.Description);

    private readonly IMongoCollection<Lot> _lots = collection.Documents;

    public Task AddAsync(Lot lot, CancellationToken cancellationToken) =>
        _lots.InsertOneAsync(lot, cancellationToken: cancellationToken);

    public async Task<Lot?> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await _lots.Find(lot => lot.Id == id).SingleOrDefaultAsync(cancellationToken);

    public async Task<Lot?> FindOwnAsync(Guid id, Guid sellerId, CancellationToken cancellationToken) =>
        await _lots.Find(lot => lot.Id == id && lot.SellerId == sellerId).SingleOrDefaultAsync(cancellationToken);

    public async Task<PublicLot?> FindPublicAsync(Guid id, CancellationToken cancellationToken) =>
        await _lots.Find(lot => lot.Id == id && lot.Status == LotStatus.Scheduled)
            .Project<PublicLot>(DetailsFields)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<PagedList<PublicLot>> SearchAsync(LotSearchQuery query, CancellationToken cancellationToken)
    {
        var filter = BuildFilter(query);

        return ReadPageAsync(
            filter,
            BuildSearch(filter, query.Sort).Project<PublicLot>(SummaryFields),
            query.Paging,
            cancellationToken);
    }

    public IFindFluent<Lot, Lot> BuildSearch(FilterDefinition<Lot> filter, LotSort sort) =>
        _lots.Find(filter).Sort(BuildSort(sort));

    public Task<PagedList<Lot>> ListOwnAsync(Guid sellerId, OwnLotsQuery query, CancellationToken cancellationToken)
    {
        var filter = Filter.Eq(lot => lot.SellerId, sellerId);

        if (query.Status is { } status)
        {
            filter &= Filter.Eq(lot => lot.Status, status);
        }

        return ReadPageAsync(
            filter,
            _lots.Find(filter).SortByDescending(lot => lot.UpdatedAt).ThenByDescending(lot => lot.Id),
            query.Paging,
            cancellationToken);
    }

    public Task<PagedList<Lot>> ListInReviewAsync(ReviewQueueQuery query, CancellationToken cancellationToken)
    {
        var filter = Filter.Eq(lot => lot.Status, LotStatus.InReview);

        return ReadPageAsync(
            filter,
            _lots.Find(filter).SortBy(lot => lot.SubmittedAt).ThenBy(lot => lot.Id),
            query.Paging,
            cancellationToken);
    }

    public async Task<Lot?> TryUpdateAsync(
        Guid id,
        Guid sellerId,
        long version,
        LotContent content,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await _lots.FindOneAndUpdateAsync(
            Editable(id, sellerId, version),
            Update
                .Set(lot => lot.Title, content.Title)
                .Set(lot => lot.Description, content.Description)
                .Set(lot => lot.SearchText, SearchText.From(content.Title, content.Description))
                .Set(lot => lot.Category, content.Category)
                .Set(lot => lot.Attributes, content.Attributes)
                .Set(lot => lot.StartPriceCents, content.StartPriceCents)
                .Set(lot => lot.StartsAt, content.StartsAt)
                .Set(lot => lot.EndsAt, content.EndsAt)
                .Set(lot => lot.UpdatedAt, now)
                .Inc(lot => lot.Version, 1),
            ReturnUpdated,
            cancellationToken);

    public async Task<Lot?> TrySubmitAsync(
        Guid id,
        Guid sellerId,
        long version,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await _lots.FindOneAndUpdateAsync(
            Editable(id, sellerId, version),
            Update
                .Set(lot => lot.Status, LotStatus.InReview)
                .Set(lot => lot.ReturnReason, null)
                .Set(lot => lot.SubmittedAt, now)
                .Set(lot => lot.UpdatedAt, now)
                .Inc(lot => lot.Submission, 1)
                .Inc(lot => lot.Version, 1),
            ReturnUpdated,
            cancellationToken);

    public async Task<bool> TryDeleteAsync(Guid id, Guid sellerId, long version, CancellationToken cancellationToken) =>
        (await _lots.DeleteOneAsync(Editable(id, sellerId, version), cancellationToken)).DeletedCount == 1;

    public async Task<DecisionDeliveryResult> ApplyDecisionAsync(
        ModerationDecision decision,
        CancellationToken cancellationToken)
    {
        DateTimeOffset? scheduledAt = decision.Outcome == DecisionOutcome.Approved ? decision.DecidedAt : null;
        var result = await _lots.UpdateOneAsync(
            lot => lot.Id == decision.LotId
                && lot.Status == LotStatus.InReview
                && lot.Submission == decision.Submission,
            Update
                .Set(lot => lot.Status, decision.LotStatus)
                .Set(lot => lot.ReturnReason, decision.Reason)
                .Set(lot => lot.ScheduledAt, scheduledAt)
                .Set(lot => lot.UpdatedAt, decision.DecidedAt)
                .Inc(lot => lot.Version, 1),
            cancellationToken: cancellationToken);

        if (result.MatchedCount == 1)
        {
            return DecisionDeliveryResult.Applied;
        }

        if (await FindAsync(decision.LotId, cancellationToken) is not { } lot)
        {
            return DecisionDeliveryResult.LotMissing;
        }

        return lot.Submission > decision.Submission
            || (lot.Submission == decision.Submission && lot.Status == decision.LotStatus)
            ? DecisionDeliveryResult.Applied
            : throw new InvalidOperationException(
                $"The lot is {lot.Status} with submission {lot.Submission}, which contradicts the decision.");
    }

    public static FilterDefinition<Lot> BuildFilter(LotSearchQuery query)
    {
        List<FilterDefinition<Lot>> filters = [Filter.Eq(lot => lot.Status, LotStatus.Scheduled)];

        if (query.Words.Length > 0)
        {
            filters.Add(Filter.Text(string.Join(' ', query.Words.Select(word => $"\"{word}\""))));
        }

        if (query.Category is { } category)
        {
            filters.Add(Filter.Eq(lot => lot.Category, category.Key));
        }

        if (query.MinPriceCents is { } minPrice)
        {
            filters.Add(Filter.Gte(lot => lot.StartPriceCents, minPrice));
        }

        if (query.MaxPriceCents is { } maxPrice)
        {
            filters.Add(Filter.Lte(lot => lot.StartPriceCents, maxPrice));
        }

        if (query.StartsFrom is { } startsFrom)
        {
            filters.Add(Filter.Gte(lot => lot.StartsAt, startsFrom));
        }

        if (query.StartsTo is { } startsTo)
        {
            filters.Add(Filter.Lte(lot => lot.StartsAt, startsTo));
        }

        foreach (var attribute in query.Attributes)
        {
            var field = $"attributes.{attribute.Key}";

            if (attribute.Value is { } value)
            {
                filters.Add(Filter.Eq(field, value));
            }

            if (attribute.From is { } from)
            {
                filters.Add(Filter.Gte(field, from));
            }

            if (attribute.To is { } to)
            {
                filters.Add(Filter.Lte(field, to));
            }
        }

        return Filter.And(filters);
    }

    private static SortDefinition<Lot> BuildSort(LotSort sort) => sort switch
    {
        LotSort.EndingSoon => Builders<Lot>.Sort.Ascending(lot => lot.EndsAt).Ascending(lot => lot.Id),
        LotSort.Newest => Builders<Lot>.Sort.Descending(lot => lot.ScheduledAt).Descending(lot => lot.Id),
        LotSort.PriceAsc => Builders<Lot>.Sort.Ascending(lot => lot.StartPriceCents).Ascending(lot => lot.Id),
        LotSort.PriceDesc => Builders<Lot>.Sort.Descending(lot => lot.StartPriceCents).Descending(lot => lot.Id),
        _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, null),
    };

    private static FilterDefinition<Lot> Editable(Guid id, Guid sellerId, long version) =>
        Filter.Eq(lot => lot.Id, id)
        & Filter.Eq(lot => lot.SellerId, sellerId)
        & Filter.In(lot => lot.Status, Lot.EditableStatuses)
        & Filter.Eq(lot => lot.Version, version);

    private async Task<PagedList<T>> ReadPageAsync<T>(
        FilterDefinition<Lot> filter,
        IFindFluent<Lot, T> find,
        Paging paging,
        CancellationToken cancellationToken)
    {
        var total = _lots.CountDocumentsAsync(filter, cancellationToken: cancellationToken);
        var items = find.Skip(paging.Offset).Limit(paging.PageSize).ToListAsync(cancellationToken);
        await Task.WhenAll(total, items);

        return new(await items, paging.Page, paging.PageSize, await total);
    }
}
