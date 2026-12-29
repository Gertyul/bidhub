namespace BidHub.Catalog.Domain;

internal sealed class LotPhoto
{
    public const int MaximumPerLot = 10;

    public required Guid Id { get; init; }

    public required LotPhotoSize[] Sizes { get; init; }
}

internal sealed class LotPhotoSize
{
    public static readonly int[] LongEdges = [320, 640, 1280, 2560];

    public required int LongEdge { get; init; }

    public required int Width { get; init; }

    public required int Height { get; init; }
}
