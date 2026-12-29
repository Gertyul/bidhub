using BidHub.Web.RateLimiting;
using Microsoft.Extensions.Options;

namespace BidHub.Catalog;

internal sealed class CatalogModuleOptions
{
    public const string SectionName = "Catalog";

    public string MongoDatabase { get; init; } = "bidhub";

    public string DemoLotsPath { get; init; } = string.Empty;

    public CatalogRateLimits RateLimits { get; init; } = new();

    public DecisionDeliveryOptions DecisionDelivery { get; init; } = new();

    public PhotoOptions Photos { get; init; } = new();
}

internal sealed class CatalogRateLimits
{
    public RateLimitRule LotCreationPerSeller { get; init; } = new(30, TimeSpan.FromHours(1));

    public RateLimitRule SearchPerClientIp { get; init; } = new(60, TimeSpan.FromMinutes(1));
}

internal sealed class DecisionDeliveryOptions
{
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(5);

    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(5);

    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(5);

    public TimeSpan MaximumRetryDelay { get; init; } = TimeSpan.FromMinutes(5);
}

internal sealed class CatalogModuleOptionsValidator : IValidateOptions<CatalogModuleOptions>
{
    private static readonly TimeSpan MaximumInterval = TimeSpan.FromHours(1);

    public ValidateOptionsResult Validate(string? name, CatalogModuleOptions options)
    {
        var failures = GetFailures(options).ToArray();

        return failures.Length == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static IEnumerable<string> GetFailures(CatalogModuleOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.MongoDatabase))
        {
            yield return "Catalog:MongoDatabase must be set.";
        }

        if (!options.RateLimits.LotCreationPerSeller.IsValid)
        {
            yield return "Catalog:RateLimits:LotCreationPerSeller must have a positive limit and a period of at most one day.";
        }

        if (!options.RateLimits.SearchPerClientIp.IsValid)
        {
            yield return "Catalog:RateLimits:SearchPerClientIp must have a positive limit and a period of at most one day.";
        }

        var delivery = options.DecisionDelivery;
        (string Name, TimeSpan Value)[] intervals =
        [
            (nameof(delivery.PollInterval), delivery.PollInterval),
            (nameof(delivery.Timeout), delivery.Timeout),
            (nameof(delivery.RetryDelay), delivery.RetryDelay),
            (nameof(delivery.MaximumRetryDelay), delivery.MaximumRetryDelay),
        ];

        foreach (var (name, _) in intervals.Where(x => x.Value <= TimeSpan.Zero || x.Value > MaximumInterval))
        {
            yield return $"Catalog:DecisionDelivery:{name} must be positive and at most one hour.";
        }

        if (delivery.MaximumRetryDelay < delivery.RetryDelay)
        {
            yield return "Catalog:DecisionDelivery:MaximumRetryDelay must not be shorter than RetryDelay.";
        }

        foreach (var failure in options.Photos.GetFailures())
        {
            yield return failure;
        }
    }
}
