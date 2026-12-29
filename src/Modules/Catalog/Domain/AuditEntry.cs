namespace BidHub.Catalog.Domain;

internal sealed class AuditEntry
{
    public required Guid Id { get; init; }

    public required Guid ActorId { get; init; }

    public required string Action { get; init; }

    public required Guid SubjectId { get; init; }

    public required string Details { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }
}
