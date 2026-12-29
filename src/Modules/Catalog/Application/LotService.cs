using BidHub.Catalog.Domain;
using BidHub.Catalog.Infrastructure;
using BidHub.Web;

namespace BidHub.Catalog.Application;

internal sealed class LotService(
    LotStore lots,
    PhotoFileStore photoFiles,
    PhotoRemoval photoRemoval,
    TimeProvider timeProvider)
{
    private readonly LotSubmissionValidator _submissionValidator = new(timeProvider);

    public async Task<OwnLot> CreateAsync(
        Guid sellerId,
        CreateLotRequest request,
        CancellationToken cancellationToken,
        string? demoKey = null)
    {
        var now = timeProvider.GetUtcNow();
        var content = ToContent(request);
        var lot = new Lot
        {
            Id = Guid.CreateVersion7(now),
            SellerId = sellerId,
            Status = LotStatus.Draft,
            Version = 1,
            Submission = 0,
            Title = content.Title,
            Description = content.Description,
            SearchText = SearchText.From(content.Title, content.Description, content.Attributes),
            Category = content.Category,
            Attributes = content.Attributes,
            StartPriceCents = content.StartPriceCents,
            StartsAt = content.StartsAt,
            EndsAt = content.EndsAt,
            CreatedAt = now,
            UpdatedAt = now,
            DemoKey = demoKey,
        };
        await lots.AddAsync(lot, cancellationToken);

        return OwnLot.From(lot);
    }

    public async Task<ApiResult<OwnLot>> FindOwnAsync(Guid id, Guid sellerId, CancellationToken cancellationToken) =>
        await lots.FindOwnAsync(id, sellerId, cancellationToken) is { } lot
            ? OwnLot.From(lot)
            : CatalogError.LotNotFound;

    public async Task<ApiResult<OwnLot>> UpdateAsync(
        Guid id,
        Guid sellerId,
        UpdateLotRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await lots.TryUpdateAsync(
            id, sellerId, request.Version, ToContent(request), timeProvider.GetUtcNow(), cancellationToken);

        return updated is null
            ? await ExplainRefusalAsync(id, sellerId, cancellationToken)
            : OwnLot.From(updated);
    }

    public async Task<ApiResult<OwnLot>> SubmitAsync(
        Guid id,
        Guid sellerId,
        long version,
        CancellationToken cancellationToken)
    {
        var lot = await lots.FindOwnAsync(id, sellerId, cancellationToken);

        if (lot is null || !lot.IsEditable || lot.Version != version)
        {
            return ExplainRefusal(lot);
        }

        var validation = _submissionValidator.Validate(lot);

        if (!validation.IsValid)
        {
            return ApiError.Validation(validation.Errors);
        }

        return await lots.TrySubmitAsync(id, sellerId, version, timeProvider.GetUtcNow(), cancellationToken) is { } submitted
            ? OwnLot.From(submitted)
            : await ExplainRefusalAsync(id, sellerId, cancellationToken);
    }

    public async Task<ApiError?> DeleteAsync(
        Guid id,
        Guid sellerId,
        long version,
        CancellationToken cancellationToken)
    {
        var lot = await lots.FindOwnAsync(id, sellerId, cancellationToken);

        if (lot is null || !lot.IsEditable || lot.Version != version)
        {
            return ExplainRefusal(lot);
        }

        var photoIds = lot.Photos.Select(photo => photo.Id).ToArray();
        var window = await photoFiles.ScheduleCheckAsync(photoIds, cancellationToken);

        if (!await lots.TryDeleteAsync(id, sellerId, version, window, CancellationToken.None))
        {
            return await ExplainRefusalAsync(id, sellerId, cancellationToken);
        }

        await photoRemoval.TryDeleteFilesAsync(photoIds);

        return null;
    }

    private static LotContent ToContent(ILotContent request)
    {
        var category = Categories.Find(request.Category)
            ?? throw new InvalidOperationException($"Category '{request.Category}' was not validated.");

        return new(
            request.Title.Trim(),
            string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            category.Key,
            LotAttributes.ToDocument(category, request.Attributes),
            request.StartPriceCents,
            ToStoredPrecision(request.StartsAt),
            ToStoredPrecision(request.EndsAt));
    }

    private static DateTimeOffset? ToStoredPrecision(DateTimeOffset? time) =>
        time is { } value ? DateTimeOffset.FromUnixTimeMilliseconds(value.ToUnixTimeMilliseconds()) : null;

    internal static ApiError ExplainRefusal(Lot? lot) => lot switch
    {
        null => CatalogError.LotNotFound,
        { IsEditable: false } => CatalogError.LotNotEditable,
        _ => CatalogError.LotChanged,
    };

    private async Task<ApiError> ExplainRefusalAsync(Guid id, Guid sellerId, CancellationToken cancellationToken) =>
        ExplainRefusal(await lots.FindOwnAsync(id, sellerId, cancellationToken));
}
