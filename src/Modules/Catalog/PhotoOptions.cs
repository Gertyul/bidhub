using BidHub.Web.RateLimiting;

namespace BidHub.Catalog;

internal sealed class PhotoOptions
{
    public string StoragePath { get; init; } = string.Empty;

    public string PublicBaseUrl { get; init; } = string.Empty;

    public long MaximumFileBytes { get; init; } = 20 * 1024 * 1024;

    public long MaximumPixels { get; init; } = 50_000_000;

    public int MinimumSide { get; init; } = 500;

    public int MaximumSide { get; init; } = 12_000;

    public int MaximumReceiving { get; init; } = 16;

    public int MaximumReceivingPerSeller { get; init; } = 4;

    public int MaximumProcessing { get; init; } = 2;

    public int ProcessingQueue { get; init; } = 16;

    public long MinimumFreeBytes { get; init; } = 1024 * 1024 * 1024;

    public int MinimumBytesPerSecond { get; init; } = 32 * 1024;

    public TimeSpan ReceiveGracePeriod { get; init; } = TimeSpan.FromSeconds(10);

    public TimeSpan ReceiveTimeout { get; init; } = TimeSpan.FromMinutes(3);

    public TimeSpan ProcessingTimeout { get; init; } = TimeSpan.FromMinutes(1);

    public TimeSpan CommitTimeout { get; init; } = TimeSpan.FromSeconds(10);

    public TimeSpan CheckDelay { get; init; } = TimeSpan.FromMinutes(10);

    public TimeSpan CleanupInterval { get; init; } = TimeSpan.FromMinutes(1);

    public TimeSpan IncomingRetention { get; init; } = TimeSpan.FromHours(1);

    public RateLimitRule UploadsPerSeller { get; init; } = new(100, TimeSpan.FromHours(1));

    public RateLimitRule ViewsPerClientIp { get; init; } = new(3000, TimeSpan.FromMinutes(1));

    public IEnumerable<string> GetFailures()
    {
        if (string.IsNullOrWhiteSpace(StoragePath))
        {
            yield return "Catalog:Photos:StoragePath must be set.";
        }

        if (PublicBaseUrl.Length > 0
            && !(Uri.TryCreate(PublicBaseUrl, UriKind.Absolute, out var url) && url.Scheme is "http" or "https"))
        {
            yield return "Catalog:Photos:PublicBaseUrl must be empty or an absolute HTTP address.";
        }

        (string Name, long Value)[] counts =
        [
            (nameof(MaximumFileBytes), MaximumFileBytes),
            (nameof(MaximumPixels), MaximumPixels),
            (nameof(MinimumSide), MinimumSide),
            (nameof(MaximumReceiving), MaximumReceiving),
            (nameof(MaximumReceivingPerSeller), MaximumReceivingPerSeller),
            (nameof(MaximumProcessing), MaximumProcessing),
            (nameof(ProcessingQueue), ProcessingQueue),
            (nameof(MinimumBytesPerSecond), MinimumBytesPerSecond),
        ];

        foreach (var (name, _) in counts.Where(x => x.Value <= 0))
        {
            yield return $"Catalog:Photos:{name} must be positive.";
        }

        if (MaximumSide < MinimumSide)
        {
            yield return "Catalog:Photos:MaximumSide must not be smaller than MinimumSide.";
        }

        if (MinimumFreeBytes < 0)
        {
            yield return "Catalog:Photos:MinimumFreeBytes must not be negative.";
        }

        (string Name, TimeSpan Value)[] intervals =
        [
            (nameof(ReceiveGracePeriod), ReceiveGracePeriod),
            (nameof(ReceiveTimeout), ReceiveTimeout),
            (nameof(ProcessingTimeout), ProcessingTimeout),
            (nameof(CommitTimeout), CommitTimeout),
            (nameof(CheckDelay), CheckDelay),
            (nameof(CleanupInterval), CleanupInterval),
            (nameof(IncomingRetention), IncomingRetention),
        ];

        foreach (var (name, _) in intervals.Where(x => x.Value <= TimeSpan.Zero || x.Value > TimeSpan.FromDays(1)))
        {
            yield return $"Catalog:Photos:{name} must be positive and at most one day.";
        }

        if (CheckDelay < 2 * CommitTimeout)
        {
            yield return "Catalog:Photos:CheckDelay must be at least twice as long as CommitTimeout.";
        }

        if (IncomingRetention < 2 * ReceiveTimeout)
        {
            yield return "Catalog:Photos:IncomingRetention must be at least twice as long as ReceiveTimeout.";
        }

        if (!UploadsPerSeller.IsValid)
        {
            yield return "Catalog:Photos:UploadsPerSeller must have a positive limit and a period of at most one day.";
        }

        if (!ViewsPerClientIp.IsValid)
        {
            yield return "Catalog:Photos:ViewsPerClientIp must have a positive limit and a period of at most one day.";
        }
    }
}
