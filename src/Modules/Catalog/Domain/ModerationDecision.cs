namespace BidHub.Catalog.Domain;

internal enum DecisionOutcome
{
    Approved,
    Returned,
}

internal sealed class ModerationDecision
{
    public required Guid Id { get; init; }

    public required Guid LotId { get; init; }

    public required int Submission { get; init; }

    public int? LotNumber { get; init; }

    public required Guid SellerId { get; init; }

    public required Guid ModeratorId { get; init; }

    public required DecisionOutcome Outcome { get; init; }

    public string? Reason { get; init; }

    public required long StartPriceCents { get; init; }

    public required DateTimeOffset StartsAt { get; init; }

    public required DateTimeOffset EndsAt { get; init; }

    public required DateTimeOffset DecidedAt { get; init; }

    public DateTimeOffset? AppliedAt { get; private set; }

    public DateTimeOffset? FailedAt { get; private set; }

    public int Attempts { get; private set; }

    public required DateTimeOffset NextAttemptAt { get; set; }

    public LotStatus LotStatus => Outcome == DecisionOutcome.Approved ? LotStatus.Scheduled : LotStatus.Returned;

    public void MarkApplied(DateTimeOffset now) => AppliedAt = now;

    public void MarkFailed(DateTimeOffset now) => FailedAt = now;

    public void Postpone(DateTimeOffset now, TimeSpan firstDelay, TimeSpan maximumDelay)
    {
        var delay = firstDelay * Math.Pow(2, Math.Min(Attempts, 30));
        Attempts++;
        NextAttemptAt = now + (delay < maximumDelay ? delay : maximumDelay);
    }
}
