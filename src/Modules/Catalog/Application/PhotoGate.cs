using System.Threading.RateLimiting;
using Microsoft.Extensions.Options;

namespace BidHub.Catalog.Application;

internal sealed class PhotoGate : IDisposable
{
    private readonly PartitionedRateLimiter<Guid> _receiving;
    private readonly ConcurrencyLimiter _processing;

    public PhotoGate(IOptions<CatalogModuleOptions> options)
    {
        var photos = options.Value.Photos;
        _receiving = PartitionedRateLimiter.CreateChained(
            PartitionedRateLimiter.Create<Guid, Guid>(sellerId => RateLimitPartition.GetConcurrencyLimiter(
                sellerId, _ => Limit(photos.MaximumReceivingPerSeller, Domain.LotPhoto.MaximumPerLot))),
            PartitionedRateLimiter.Create<Guid, bool>(_ => RateLimitPartition.GetConcurrencyLimiter(
                true, _ => Limit(photos.MaximumReceiving, photos.MaximumReceiving))));
        _processing = new(Limit(photos.MaximumProcessing, photos.ProcessingQueue));
    }

    public ValueTask<RateLimitLease> EnterReceivingAsync(Guid sellerId, CancellationToken cancellationToken) =>
        _receiving.AcquireAsync(sellerId, 1, cancellationToken);

    public ValueTask<RateLimitLease> EnterProcessingAsync(CancellationToken cancellationToken) =>
        _processing.AcquireAsync(1, cancellationToken);

    public void Dispose()
    {
        _receiving.Dispose();
        _processing.Dispose();
    }

    private static ConcurrencyLimiterOptions Limit(int permits, int queue) => new()
    {
        PermitLimit = permits,
        QueueLimit = queue,
        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
    };
}
