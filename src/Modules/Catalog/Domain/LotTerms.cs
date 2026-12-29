namespace BidHub.Catalog.Domain;

internal static class LotTerms
{
    public const long CentsPerDollar = 100;
    public const long MinimumPriceCents = CentsPerDollar;
    public const long MaximumPriceCents = 1_000_000 * CentsPerDollar;

    public static readonly TimeSpan MinimumLead = TimeSpan.FromHours(1);
    public static readonly TimeSpan MaximumLead = TimeSpan.FromDays(90);
    public static readonly TimeSpan MinimumDuration = TimeSpan.FromHours(1);
    public static readonly TimeSpan MaximumDuration = TimeSpan.FromDays(30);
}
