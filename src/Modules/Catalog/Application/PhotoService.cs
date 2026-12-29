using BidHub.Catalog.Domain;
using BidHub.Catalog.Infrastructure;
using BidHub.Web;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BidHub.Catalog.Application;

internal sealed class PhotoService(
    LotStore lots,
    PhotoFileStore files,
    IPhotoStorage storage,
    IncomingPhotos incoming,
    PhotoProcessor processor,
    PhotoGate gate,
    PhotoRemoval removal,
    IOptions<CatalogModuleOptions> options,
    TimeProvider timeProvider,
    ILogger<PhotoService> logger)
{
    private readonly PhotoOptions _options = options.Value.Photos;

    public async Task<ApiResult<OwnLot>> UploadAsync(
        Guid lotId,
        Guid sellerId,
        Stream body,
        CancellationToken cancellationToken,
        byte[]? normalMap = null)
    {
        if (ExplainRefusal(await lots.FindOwnAsync(lotId, sellerId, cancellationToken)) is { } refusal)
        {
            return refusal;
        }

        try
        {
            var received = await ReceiveAsync(sellerId, body, cancellationToken);

            if (received.Value is not { } file)
            {
                return received.Error!;
            }

            ApiResult<ProcessedPhoto> processed;

            using (file)
            {
                processed = await ProcessAsync(file, cancellationToken);
            }

            return processed.Value is { } photo
                ? await SaveAsync(lotId, sellerId, photo, normalMap, cancellationToken)
                : processed.Error!;
        }
        catch (PhotoStorageException exception)
        {
            logger.LogError(exception, "A photo of lot {LotId} was not saved", lotId);

            return PhotoError.StorageUnavailable;
        }
    }

    public async Task<ApiResult<OwnLot>> OrderAsync(
        Guid lotId,
        Guid sellerId,
        OrderPhotosRequest request,
        CancellationToken cancellationToken)
    {
        var lot = await lots.FindOwnAsync(lotId, sellerId, cancellationToken);

        if (lot is null || !lot.IsEditable || lot.Version != request.Version)
        {
            return LotService.ExplainRefusal(lot);
        }

        var photos = lot.Photos.ToDictionary(photo => photo.Id);

        if (request.PhotoIds.Length != photos.Count || !request.PhotoIds.All(photos.ContainsKey))
        {
            return ApiError.Validation(
            [
                new ValidationFailure(
                    nameof(OrderPhotosRequest.PhotoIds), "'Photo Ids' must list every photo of the lot exactly once."),
            ]);
        }

        var updated = await lots.TryOrderPhotosAsync(
            lotId,
            sellerId,
            request.Version,
            [.. request.PhotoIds.Select(id => photos[id])],
            timeProvider.GetUtcNow(),
            cancellationToken);

        return updated is null
            ? LotService.ExplainRefusal(await lots.FindOwnAsync(lotId, sellerId, cancellationToken))
            : OwnLot.From(updated);
    }

    public async Task<ApiResult<OwnLot>> RemoveAsync(
        Guid lotId,
        Guid sellerId,
        long version,
        Guid photoId,
        CancellationToken cancellationToken)
    {
        var lot = await lots.FindOwnAsync(lotId, sellerId, cancellationToken);

        if (lot is null || !lot.IsEditable || lot.Version != version)
        {
            return LotService.ExplainRefusal(lot);
        }

        if (lot.Photos.All(photo => photo.Id != photoId))
        {
            return PhotoError.NotFound;
        }

        var window = await files.ScheduleCheckAsync([photoId], cancellationToken);
        var updated = await lots.TryRemovePhotoAsync(
            lotId, sellerId, version, photoId, window, timeProvider.GetUtcNow(), CancellationToken.None);

        if (updated is null)
        {
            return LotService.ExplainRefusal(await lots.FindOwnAsync(lotId, sellerId, cancellationToken));
        }

        await removal.TryDeleteFilesAsync([photoId]);

        return OwnLot.From(updated);
    }

    private static ApiError? ExplainRefusal(Lot? lot) => lot switch
    {
        null => CatalogError.LotNotFound,
        { IsEditable: false } => CatalogError.LotNotEditable,
        { Photos.Length: >= LotPhoto.MaximumPerLot } => PhotoError.TooMany,
        _ => null,
    };

    private async Task<ApiResult<IncomingPhoto>> ReceiveAsync(
        Guid sellerId,
        Stream body,
        CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterReceivingAsync(sellerId, cancellationToken);

        if (!lease.IsAcquired)
        {
            return PhotoError.Busy;
        }

        if (!incoming.HasFreeSpace())
        {
            logger.LogError("Photo storage has less than {MinimumFreeBytes} free bytes", _options.MinimumFreeBytes);

            return PhotoError.StorageUnavailable;
        }

        try
        {
            return await incoming.ReceiveAsync(body, cancellationToken) is { } photo
                ? photo
                : PhotoError.TooLarge(_options);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return PhotoError.ReceiveTimeout;
        }
        catch (BadHttpRequestException exception)
            when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return PhotoError.TooLarge(_options);
        }
    }

    private async Task<ApiResult<ProcessedPhoto>> ProcessAsync(IncomingPhoto file, CancellationToken cancellationToken)
    {
        using var lease = await gate.EnterProcessingAsync(cancellationToken);

        if (!lease.IsAcquired)
        {
            return PhotoError.Busy;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.ProcessingTimeout);

        try
        {
            return await Task.Run(() => processor.Process(file.Path, timeout.Token), timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return PhotoError.TooSlow;
        }
    }

    private async Task<ApiResult<OwnLot>> SaveAsync(
        Guid lotId,
        Guid sellerId,
        ProcessedPhoto processed,
        byte[]? normalMap,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var photo = new LotPhoto
        {
            Id = Guid.CreateVersion7(now),
            Kind = processed.Kind,
            HasNormalMap = normalMap is not null,
            Sizes = [.. processed.Sizes.Select(encoded => encoded.Size)],
        };
        cancellationToken.ThrowIfCancellationRequested();
        await files.RegisterAsync(photo.Id, lotId, CancellationToken.None);

        try
        {
            foreach (var (size, content) in processed.Sizes)
            {
                await storage.WriteAsync(photo.Id, size.LongEdge, content, CancellationToken.None);
            }

            if (normalMap is not null)
            {
                await storage.WriteNormalMapAsync(photo.Id, normalMap, CancellationToken.None);
            }
        }
        catch (PhotoStorageException)
        {
            await removal.TryDeleteFilesAsync([photo.Id]);
            throw;
        }

        if (await files.TryStartAttachingAsync(photo.Id, CancellationToken.None) is not { } file)
        {
            logger.LogWarning("Photo {PhotoId} was saved too late and will be deleted", photo.Id);
            await removal.TryDeleteFilesAsync([photo.Id]);

            return PhotoError.Expired;
        }

        var updated = await lots.TryAddPhotoAsync(
            lotId, sellerId, photo, files.GetWindow(file), now, CancellationToken.None);

        if (updated is null)
        {
            await removal.TryDeleteFilesAsync([photo.Id]);

            return ExplainRefusal(await lots.FindOwnAsync(lotId, sellerId, CancellationToken.None))
                ?? PhotoError.Expired;
        }

        await TryConfirmAsync(file);

        return OwnLot.From(updated);
    }

    private async Task TryConfirmAsync(PhotoFile file)
    {
        try
        {
            await files.TryConfirmAsync(file, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Photo {PhotoId} is attached, Worker will confirm it", file.Id);
        }
    }
}
