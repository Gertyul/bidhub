namespace BidHub.Catalog.Domain;

internal enum PhotoFileState
{
    Uploading,
    Attaching,
    Attached,
    Deleting,
}

internal sealed class PhotoFile
{
    public required Guid Id { get; init; }

    public required Guid LotId { get; init; }

    public required PhotoFileState State { get; init; }

    public DateTime? CheckAt { get; init; }
}
