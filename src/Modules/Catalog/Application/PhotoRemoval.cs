using BidHub.Catalog.Infrastructure;
using Microsoft.Extensions.Logging;

namespace BidHub.Catalog.Application;

internal sealed class PhotoRemoval(PhotoFileStore files, IPhotoStorage storage, ILogger<PhotoRemoval> logger)
{
    public async Task TryDeleteFilesAsync(IEnumerable<Guid> photoIds)
    {
        foreach (var photoId in photoIds)
        {
            try
            {
                await files.TryStartDeletingAsync(photoId, CancellationToken.None);
                storage.Delete(photoId);
                await files.ForgetAsync(photoId, CancellationToken.None);
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Files of photo {PhotoId} were not deleted, Worker will delete them", photoId);
            }
        }
    }
}
