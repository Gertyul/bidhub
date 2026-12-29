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

    private static readonly FilterDefinition<Lot> IsPublic = Filter.In(lot => lot.Status, Lot.PublicStatuses);

    private static readonly ProjectionDefinition<Lot> SummaryFields = Builders<Lot>.Projection
        .Include(lot => lot.Number)
        .Include(lot => lot.Title)
        .Include(lot => lot.Category)
        .Include(lot => lot.Attributes)
        .Include(lot => lot.Photos)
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
        await _lots.Find(Filter.Eq(lot => lot.Id, id) & IsPublic)
            .Project<PublicLot>(DetailsFields)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<PagedList<PublicLot>> SearchAsync(
        LotSearchQuery query,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var filter = BuildFilter(query, now);

        return ReadPageAsync(
            filter,
            BuildSearch(filter, query.Sort).Project<PublicLot>(SummaryFields),
            query.Paging,
            cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, long>> CountByCategoryAsync(
        LotSearchQuery query,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var counts = await _lots.Aggregate()
            .Match(BuildFilter(query with { Category = null, Attributes = [] }, now))
            .SortByCount(lot => lot.Category)
            .ToListAsync(cancellationToken);

        return counts.ToDictionary(count => count.Id, count => count.Count);
    }

    public async Task<IReadOnlyList<Lot>> ListDemoAsync(string demoKey, CancellationToken cancellationToken) =>
        await _lots.Find(lot => lot.DemoKey == demoKey).ToListAsync(cancellationToken);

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
                .Set(lot => lot.SearchText, SearchText.From(content.Title, content.Description, content.Attributes))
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

    public async Task<bool> TryDeleteAsync(
        Guid id,
        Guid sellerId,
        long version,
        CommitWindow window,
        CancellationToken cancellationToken) =>
        await _lots.FindOneAndDeleteAsync(
            Editable(id, sellerId, version) & window.IsOpen<Lot>(),
            new FindOneAndDeleteOptions<Lot> { MaxTime = window.Timeout },
            cancellationToken) is not null;

    public async Task<Lot?> TryAddPhotoAsync(
        Guid id,
        Guid sellerId,
        LotPhoto photo,
        CommitWindow window,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await _lots.FindOneAndUpdateAsync(
            Editable(id, sellerId)
                & Filter.SizeLt(lot => lot.Photos, LotPhoto.MaximumPerLot)
                & window.IsOpen<Lot>(),
            Update
                .Push(lot => lot.Photos, photo)
                .Set(lot => lot.UpdatedAt, now)
                .Inc(lot => lot.Version, 1),
            ReturnUpdatedWithin(window),
            cancellationToken);

    public async Task<Lot?> TryRemovePhotoAsync(
        Guid id,
        Guid sellerId,
        long version,
        Guid photoId,
        CommitWindow window,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await _lots.FindOneAndUpdateAsync(
            Editable(id, sellerId, version) & HasPhoto(photoId) & window.IsOpen<Lot>(),
            Update
                .PullFilter(lot => lot.Photos, photo => photo.Id == photoId)
                .Set(lot => lot.UpdatedAt, now)
                .Inc(lot => lot.Version, 1),
            ReturnUpdatedWithin(window),
            cancellationToken);

    public async Task<Lot?> TryOrderPhotosAsync(
        Guid id,
        Guid sellerId,
        long version,
        LotPhoto[] photos,
        DateTimeOffset now,
        CancellationToken cancellationToken) =>
        await _lots.FindOneAndUpdateAsync(
            Editable(id, sellerId, version),
            Update
                .Set(lot => lot.Photos, photos)
                .Set(lot => lot.UpdatedAt, now)
                .Inc(lot => lot.Version, 1),
            ReturnUpdated,
            cancellationToken);

    public Task<bool> HasPhotoAsync(Guid id, Guid photoId, CancellationToken cancellationToken) =>
        _lots.Find(Filter.Eq(lot => lot.Id, id) & HasPhoto(photoId)).AnyAsync(cancellationToken);

    public Task<bool> HasPublicPhotoAsync(Guid id, Guid photoId, int longEdge, CancellationToken cancellationToken) =>
        HasPhotoSizeAsync(id, photoId, longEdge, IsPublic, cancellationToken);

    public Task<bool> HasPublicNormalMapAsync(Guid id, Guid photoId, CancellationToken cancellationToken) =>
        _lots.Find(Filter.Eq(lot => lot.Id, id)
                & IsPublic
                & Filter.ElemMatch(lot => lot.Photos, photo => photo.Id == photoId && photo.HasNormalMap))
            .AnyAsync(cancellationToken);

    public Task<bool> HasOwnPhotoAsync(
        Guid id,
        Guid sellerId,
        Guid photoId,
        int longEdge,
        CancellationToken cancellationToken) =>
        HasPhotoSizeAsync(id, photoId, longEdge, Filter.Eq(lot => lot.SellerId, sellerId), cancellationToken);

    public Task<bool> HasPhotoInReviewAsync(Guid id, Guid photoId, int longEdge, CancellationToken cancellationToken) =>
        HasPhotoSizeAsync(id, photoId, longEdge, Filter.Eq(lot => lot.Status, LotStatus.InReview), cancellationToken);

    public async Task<DecisionDeliveryResult> ApplyDecisionAsync(
        ModerationDecision decision,
        CancellationToken cancellationToken)
    {
        DateTimeOffset? scheduledAt = decision.Outcome == DecisionOutcome.Approved ? decision.DecidedAt : null;
        var result = await _lots.UpdateOneAsync(
            lot => lot.Id == decision.LotId
                && lot.Submission == decision.Submission
                && (lot.Status == LotStatus.InReview
                    || (lot.Status == LotStatus.Scheduled && lot.Number == null)),
            Update
                .Set(lot => lot.Number, decision.LotNumber)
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

    public static FilterDefinition<Lot> BuildFilter(LotSearchQuery query, DateTimeOffset now)
    {
        List<FilterDefinition<Lot>> filters = [IsPublic, Filter.Gt(lot => lot.StartsAt, now)];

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
        LotSort.StartingSoon => Builders<Lot>.Sort.Ascending(lot => lot.StartsAt).Ascending(lot => lot.Id),
        LotSort.Newest => Builders<Lot>.Sort.Descending(lot => lot.ScheduledAt).Descending(lot => lot.Id),
        LotSort.PriceAsc => Builders<Lot>.Sort.Ascending(lot => lot.StartPriceCents).Ascending(lot => lot.Id),
        LotSort.PriceDesc => Builders<Lot>.Sort.Descending(lot => lot.StartPriceCents).Descending(lot => lot.Id),
        _ => throw new ArgumentOutOfRangeException(nameof(sort), sort, null),
    };

    private static FilterDefinition<Lot> Editable(Guid id, Guid sellerId, long version) =>
        Editable(id, sellerId) & Filter.Eq(lot => lot.Version, version);

    private static FilterDefinition<Lot> Editable(Guid id, Guid sellerId) =>
        Filter.Eq(lot => lot.Id, id)
        & Filter.Eq(lot => lot.SellerId, sellerId)
        & Filter.In(lot => lot.Status, Lot.EditableStatuses);

    private static FilterDefinition<Lot> HasPhoto(Guid photoId) =>
        Filter.ElemMatch(lot => lot.Photos, photo => photo.Id == photoId);

    private static FindOneAndUpdateOptions<Lot> ReturnUpdatedWithin(CommitWindow window) =>
        new() { ReturnDocument = ReturnDocument.After, MaxTime = window.Timeout };

    private Task<bool> HasPhotoSizeAsync(
        Guid id,
        Guid photoId,
        int longEdge,
        FilterDefinition<Lot> access,
        CancellationToken cancellationToken) =>
        _lots.Find(Filter.Eq(lot => lot.Id, id)
                & access
                & Filter.ElemMatch(
                    lot => lot.Photos,
                    photo => photo.Id == photoId && photo.Sizes.Any(size => size.LongEdge == longEdge)))
            .AnyAsync(cancellationToken);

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
