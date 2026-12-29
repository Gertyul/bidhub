using MongoDB.Bson;

namespace BidHub.Catalog.Domain;

internal sealed class Lot
{
    public static readonly LotStatus[] EditableStatuses = [LotStatus.Draft, LotStatus.Returned];

    public static readonly LotStatus[] PublicStatuses = [LotStatus.Scheduled];

    public required Guid Id { get; init; }

    public int? Number { get; init; }

    public required Guid SellerId { get; init; }

    public required LotStatus Status { get; init; }

    public required long Version { get; init; }

    public required int Submission { get; init; }

    public required string Title { get; init; }

    public string? Description { get; init; }

    public required string SearchText { get; init; }

    public required string Category { get; init; }

    public required BsonDocument Attributes { get; init; }

    public LotPhoto[] Photos { get; init; } = [];

    public long? StartPriceCents { get; init; }

    public DateTimeOffset? StartsAt { get; init; }

    public DateTimeOffset? EndsAt { get; init; }

    public string? ReturnReason { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset UpdatedAt { get; init; }

    public DateTimeOffset? SubmittedAt { get; init; }

    public DateTimeOffset? ScheduledAt { get; init; }

    public string? DemoKey { get; init; }

    public bool IsEditable => EditableStatuses.Contains(Status);

    public bool WasSubmitted => Submission > 0;

    public bool AwaitsDecision(int submission) => Status == LotStatus.InReview && Submission == submission;
}
