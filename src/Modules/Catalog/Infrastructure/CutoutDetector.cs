using NetVips;

namespace BidHub.Catalog.Infrastructure;

internal static class CutoutDetector
{
    private const int SampleSide = 320;
    private const int EdgeDepth = 3;
    private const double TransparentBelow = 26;
    private const double MinimumClearEdge = 0.5;
    private const int MinimumClearEdges = 3;
    private const double MinimumClearArea = 0.15;
    private const double MaximumClearArea = 0.98;

    public static bool IsCutout(Image photo)
    {
        if (!photo.HasAlpha())
        {
            return false;
        }

        using var sample = photo.ThumbnailImage(SampleSide, height: SampleSide, size: Enums.Size.Down);
        using var alpha = sample[sample.Bands - 1];
        using var clear = (alpha < TransparentBelow).CopyMemory();
        var (width, height) = (clear.Width, clear.Height);

        return GetShare(clear) is >= MinimumClearArea and <= MaximumClearArea
            && new[]
            {
                IsClear(clear, 0, 0, width, EdgeDepth),
                IsClear(clear, 0, height - EdgeDepth, width, EdgeDepth),
                IsClear(clear, 0, 0, EdgeDepth, height),
                IsClear(clear, width - EdgeDepth, 0, EdgeDepth, height),
            }.Count(isClear => isClear) >= MinimumClearEdges;
    }

    private static bool IsClear(Image clear, int left, int top, int width, int height)
    {
        using var edge = clear.ExtractArea(left, top, width, height);

        return GetShare(edge) >= MinimumClearEdge;
    }

    private static double GetShare(Image clear) => clear.Avg() / byte.MaxValue;
}
