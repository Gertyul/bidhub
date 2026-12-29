using BidHub.Catalog.Domain;
using BidHub.Catalog.Infrastructure;
using Microsoft.Extensions.Logging;

namespace BidHub.Catalog.Application;

internal sealed class PhotoCleanup(
    PhotoFileStore files,
    LotStore lots,
    IPhotoStorage storage,
    ILogger<PhotoCleanup> logger)
{
    public async Task<bool> CheckNextAsync(CancellationToken cancellationToken)
    {
        if (await files.ClaimNextCheckAsync(cancellationToken) is not { } file)
        {
            return false;
        }

        try
        {
            await CheckAsync(file, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(
                exception, "Photo {PhotoId} was not checked, next attempt at {NextAttemptAt}", file.Id, file.CheckAt);
        }

        return true;
    }

    private async Task CheckAsync(PhotoFile file, CancellationToken cancellationToken)
    {
        if (file.State == PhotoFileState.Deleting)
        {
            storage.Delete(file.Id);
            await files.ForgetAsync(file.Id, cancellationToken);

            return;
        }

        if (file.State != PhotoFileState.Uploading
            && await lots.HasPhotoAsync(file.LotId, file.Id, cancellationToken))
        {
            await files.TryConfirmAsync(file, cancellationToken);

            return;
        }

        if (await files.TryStartDeletingAsync(file, cancellationToken) is not null)
        {
            storage.Delete(file.Id);
        }
    }
}
