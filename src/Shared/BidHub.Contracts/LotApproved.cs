namespace BidHub.Contracts;

public sealed record LotApproved(
    Guid EventId,
    Guid LotId,
    Guid SellerId,
    string Title,
    long StartPriceCents,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    DateTimeOffset ApprovedAt);
