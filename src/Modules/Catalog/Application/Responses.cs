using BidHub.Catalog.Domain;

namespace BidHub.Catalog.Application;

internal sealed record PagedList<T>(IReadOnlyList<T> Items, int Page, int PageSize, long Total)
{
    public PagedList<TResult> Select<TResult>(Func<T, TResult> map) => new([.. Items.Select(map)], Page, PageSize, Total);
}

internal sealed record CategoryCount(string Key, long Count);

internal sealed record LotCatalogue(
    IReadOnlyList<PublicLotSummary> Items,
    int Page,
    int PageSize,
    long Total,
    IReadOnlyList<CategoryCount> Categories)
{
    public static LotCatalogue From(
        PagedList<PublicLot> lots,
        IReadOnlyDictionary<string, long> counts,
        Category? selected,
        string photoBaseUrl) => new(
            [.. lots.Items.Select(lot => PublicLotSummary.From(lot, photoBaseUrl))],
            lots.Page,
            lots.PageSize,
            lots.Total,
            [
                .. Domain.Categories.All.Select(category => new CategoryCount(
                    category.Key,
                    category == selected ? lots.Total : counts.GetValueOrDefault(category.Key))),
            ]);
}

internal sealed record PublicLotSummary(
    Guid Id,
    int Number,
    string Title,
    string Category,
    IReadOnlyDictionary<string, object> Attributes,
    PhotoResponse? Photo,
    long StartPriceCents,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt)
{
    public static PublicLotSummary From(PublicLot lot, string photoBaseUrl) => new(
        lot.Id,
        lot.Number,
        lot.Title,
        lot.Category,
        LotAttributes.ToResponse(lot.Attributes),
        PhotoResponse.Public(lot.Id, lot.Photos.Take(1), photoBaseUrl).FirstOrDefault(),
        lot.StartPriceCents,
        lot.StartsAt,
        lot.EndsAt);
}

internal sealed record PublicLotDetails(
    Guid Id,
    int Number,
    string Title,
    string? Description,
    string Category,
    IReadOnlyDictionary<string, object> Attributes,
    PhotoResponse[] Photos,
    long StartPriceCents,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt)
{
    public static PublicLotDetails From(PublicLot lot, string photoBaseUrl) => new(
        lot.Id,
        lot.Number,
        lot.Title,
        lot.Description,
        lot.Category,
        LotAttributes.ToResponse(lot.Attributes),
        PhotoResponse.Public(lot.Id, lot.Photos, photoBaseUrl),
        lot.StartPriceCents,
        lot.StartsAt,
        lot.EndsAt);
}

internal sealed record OwnLot(
    Guid Id,
    int? Number,
    string Status,
    long Version,
    string Title,
    string? Description,
    string Category,
    IReadOnlyDictionary<string, object> Attributes,
    PhotoResponse[] Photos,
    long? StartPriceCents,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    string? ReturnReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? SubmittedAt)
{
    public static OwnLot From(Lot lot) => new(
        lot.Id,
        lot.Number,
        lot.Status.ToString(),
        lot.Version,
        lot.Title,
        lot.Description,
        lot.Category,
        LotAttributes.ToResponse(lot.Attributes),
        PhotoResponse.Own(lot),
        lot.StartPriceCents,
        lot.StartsAt,
        lot.EndsAt,
        lot.ReturnReason,
        lot.CreatedAt,
        lot.UpdatedAt,
        lot.SubmittedAt);
}

internal sealed record LotUnderReview(
    Guid Id,
    int Submission,
    Guid SellerId,
    string Title,
    string? Description,
    string Category,
    IReadOnlyDictionary<string, object> Attributes,
    PhotoResponse[] Photos,
    long? StartPriceCents,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    DateTimeOffset? SubmittedAt)
{
    public static LotUnderReview From(Lot lot) => new(
        lot.Id,
        lot.Submission,
        lot.SellerId,
        lot.Title,
        lot.Description,
        lot.Category,
        LotAttributes.ToResponse(lot.Attributes),
        PhotoResponse.InReview(lot),
        lot.StartPriceCents,
        lot.StartsAt,
        lot.EndsAt,
        lot.SubmittedAt);
}

internal sealed record DecisionResponse(Guid LotId, int Submission, string Status, string? Reason, DateTimeOffset DecidedAt)
{
    public static DecisionResponse From(ModerationDecision decision) => new(
        decision.LotId,
        decision.Submission,
        decision.LotStatus.ToString(),
        decision.Reason,
        decision.DecidedAt);
}

internal sealed record CategoryResponse(string Key, string Name, AttributeResponse[] Attributes)
{
    public static readonly CategoryResponse[] All =
    [
        .. Categories.All.Select(category => new CategoryResponse(
            category.Key,
            category.Name,
            [.. category.Attributes.Select(AttributeResponse.From)])),
    ];
}

internal sealed record AttributeResponse(
    string Key,
    string Name,
    string Type,
    bool Required,
    long? Minimum,
    long? Maximum,
    int? MaximumLength,
    string[]? Options)
{
    public static AttributeResponse From(AttributeDefinition attribute) => new(
        attribute.Key,
        attribute.Name,
        attribute.Type.ToString(),
        attribute.IsRequired,
        attribute.Type == AttributeType.Number ? attribute.Minimum : null,
        attribute.Type == AttributeType.Number ? attribute.Maximum : null,
        attribute.Type == AttributeType.Text ? AttributeDefinition.MaximumTextLength : null,
        attribute.Type == AttributeType.Choice ? attribute.Options : null);
}
