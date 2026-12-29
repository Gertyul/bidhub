using BidHub.Catalog.Application;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BidHub.Catalog.Infrastructure;

internal sealed class PhotoCleanupWorker(
    PhotoCleanup cleanup,
    IncomingPhotos incoming,
    IOptions<CatalogModuleOptions> options,
    ILogger<PhotoCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.Photos.CleanupInterval);

        do
        {
            try
            {
                while (await cleanup.CheckNextAsync(stoppingToken))
                {
                }
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Photo files could not be checked");
            }

            try
            {
                incoming.DeleteAbandoned();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                logger.LogError(exception, "Abandoned uploads could not be deleted");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
