using NetVips;

namespace BidHub.IntegrationTests.Catalog;

internal static class TestPhotos
{
    private static readonly double[] Red = [220, 20, 20];
    private static readonly double[] Blue = [20, 20, 220];

    public static byte[] Small { get; } = Jpeg(500, 500);

    public static byte[] Jpeg(int width, int height)
    {
        using var image = TwoColors(width, height);

        return image.JpegsaveBuffer(q: 90);
    }

    public static byte[] JpegFromPhone(int width, int height)
    {
        using var image = TwoColors(width, height);
        using var tagged = image.Mutate(x =>
        {
            x.Set(GValue.GIntType, "orientation", 6);
            x.Set(GValue.GStrType, "exif-ifd0-Model", "SecretPhone");
            x.Set(GValue.GStrType, "exif-ifd3-GPSLatitude", "50/1 27/1 0/1");
        });

        return tagged.JpegsaveBuffer(q: 90);
    }

    public static byte[] Png(int width, int height)
    {
        using var image = TwoColors(width, height);

        return image.PngsaveBuffer();
    }

    public static byte[] FlatPng(int width, int height)
    {
        using var image = Image.Black(width, height);

        return image.PngsaveBuffer(compression: 9);
    }

    public static byte[] NoisyPng(int width, int height)
    {
        using var noise = Image.Gaussnoise(width, height, sigma: 40, mean: 128);
        using var image = noise.Cast(Enums.BandFormat.Uchar);

        return image.PngsaveBuffer(compression: 1);
    }

    public static byte[] NoisyJpeg(int width, int height)
    {
        using var noise = Image.Gaussnoise(width, height, sigma: 40, mean: 128);
        using var image = noise.Cast(Enums.BandFormat.Uchar);

        return image.JpegsaveBuffer(q: 80);
    }

    public static byte[] JpegWithManyScans(int width, int height, int copies)
    {
        using var image = TwoColors(width, height);
        var jpeg = image.JpegsaveBuffer(interlace: true);
        var lastScan = jpeg.AsSpan().LastIndexOf((ReadOnlySpan<byte>)[0xFF, 0xDA]);
        var scan = jpeg[lastScan..^2];

        return [.. jpeg[..^2], .. Enumerable.Repeat(scan, copies).SelectMany(bytes => bytes), 0xFF, 0xD9];
    }

    public static byte[] ProgressiveJpeg(int width, int height)
    {
        using var image = TwoColors(width, height);

        return image.JpegsaveBuffer(interlace: true);
    }

    public static byte[] Webp(int width, int height)
    {
        using var image = TwoColors(width, height);

        return image.WebpsaveBuffer();
    }

    public static byte[] AnimatedWebp(int width, int height, int frames)
    {
        using var coordinates = Image.Xyz(width, height * frames);
        using var brightness = (coordinates[1] * 255 / (height * frames)).Cast(Enums.BandFormat.Uchar);
        using var colored = brightness.Bandjoin([brightness, brightness]).Copy(interpretation: Enums.Interpretation.Srgb);

        return colored.WebpsaveBuffer(effort: 0, pageHeight: height);
    }

    private static Image TwoColors(int width, int height)
    {
        using var black = Image.Black(width / 2, height);
        using var left = black.NewFromImage(Red);
        using var other = Image.Black(width - (width / 2), height);
        using var right = other.NewFromImage(Blue);
        using var joined = left.Join(right, Enums.Direction.Horizontal);

        return joined.Cast(Enums.BandFormat.Uchar).Copy(interpretation: Enums.Interpretation.Srgb);
    }
}
