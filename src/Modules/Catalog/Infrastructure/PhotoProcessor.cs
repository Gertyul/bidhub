using BidHub.Catalog.Application;
using BidHub.Catalog.Domain;
using BidHub.Web;
using Microsoft.Extensions.Options;
using NetVips;

namespace BidHub.Catalog.Infrastructure;

internal sealed record EncodedPhoto(LotPhotoSize Size, byte[] Content);

internal sealed record ProcessedPhoto(PhotoKind Kind, EncodedPhoto[] Sizes);

internal sealed class PhotoProcessor
{
    private const int Quality = 82;
    private const int ThreadsPerPhoto = 2;
    private const int MaximumScans = 32;
    private const string PageCount = "n-pages";

    private readonly PhotoOptions _options;

    public PhotoProcessor(IOptions<CatalogModuleOptions> options)
    {
        _options = options.Value.Photos;
        NetVips.NetVips.Concurrency = ThreadsPerPhoto;
        Cache.Max = 0;
        Operation.Block("VipsForeignLoad", true);

        foreach (var loader in new[] { "VipsForeignLoadJpeg", "VipsForeignLoadPng", "VipsForeignLoadWebp" })
        {
            Operation.Block(loader, false);
        }
    }

    public ApiResult<ProcessedPhoto> Process(string path, CancellationToken cancellationToken)
    {
        if (!PhotoSignature.IsSupported(path))
        {
            return PhotoError.UnsupportedType;
        }

        if (PhotoSignature.HasMoreScans(path, MaximumScans))
        {
            return PhotoError.TooSlow;
        }

        try
        {
            using (var header = Image.NewFromFile(path, access: Enums.Access.Sequential))
            {
                if (FindProblem(header) is { } problem)
                {
                    return problem;
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            return Encode(path, cancellationToken);
        }
        catch (VipsException) when (!cancellationToken.IsCancellationRequested)
        {
            return PhotoError.Damaged;
        }
        catch (VipsException)
        {
            throw new OperationCanceledException(cancellationToken);
        }
    }

    private static ProcessedPhoto Encode(string path, CancellationToken cancellationToken)
    {
        var largest = LotPhotoSize.LongEdges[^1];
        using var reduced = Image.Thumbnail(
            path,
            largest,
            height: largest,
            size: Enums.Size.Down,
            noRotate: true,
            outputProfile: "srgb",
            failOn: Enums.FailOn.Error);
        using var decoded = Run(reduced, image => image.CopyMemory(), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        using var upright = decoded.Autorot();
        using var photo = Run(upright, image => image.CopyMemory(), cancellationToken);
        var actual = Math.Max(photo.Width, photo.Height);
        var sizes = new List<EncodedPhoto>();

        foreach (var longEdge in LotPhotoSize.LongEdges)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var resized = photo.ThumbnailImage(longEdge, height: longEdge, size: Enums.Size.Down);
            var content = Run(
                resized,
                image => image.WebpsaveBuffer(q: Quality, keep: Enums.ForeignKeep.None),
                cancellationToken);
            sizes.Add(new(
                new LotPhotoSize { LongEdge = longEdge, Width = resized.Width, Height = resized.Height },
                content));

            if (longEdge >= actual)
            {
                break;
            }
        }

        return new(CutoutDetector.IsCutout(photo) ? PhotoKind.Cutout : PhotoKind.Photo, [.. sizes]);
    }

    private static T Run<T>(Image image, Func<Image, T> operation, CancellationToken cancellationToken)
    {
        using var interruption = cancellationToken.Register(() => image.SetKill(true));

        return operation(image);
    }

    private ApiError? FindProblem(Image header)
    {
        var frames = header.Contains(PageCount) ? Convert.ToInt64(header.Get(PageCount)) : 1;

        if (header.Width > _options.MaximumSide
            || header.Height > _options.MaximumSide
            || (long)header.Width * header.Height * frames > _options.MaximumPixels)
        {
            return PhotoError.TooManyPixels(_options);
        }

        if (frames > 1)
        {
            return PhotoError.Animated;
        }

        return Math.Min(header.Width, header.Height) < _options.MinimumSide
            ? PhotoError.TooSmall(_options)
            : null;
    }
}

internal static class PhotoSignature
{
    private const int Length = 12;
    private const int BufferSize = 81_920;

    private static ReadOnlySpan<byte> JpegStart => [0xFF, 0xD8, 0xFF];

    private static ReadOnlySpan<byte> JpegScan => [0xFF, 0xDA];

    public static bool IsSupported(string path)
    {
        Span<byte> start = stackalloc byte[Length];
        using var file = File.OpenRead(path);
        var count = file.ReadAtLeast(start, Length, throwOnEndOfStream: false);

        return count == Length
            && (start.StartsWith(JpegStart)
                || start.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])
                || (start.StartsWith("RIFF"u8) && start[8..].SequenceEqual("WEBP"u8)));
    }

    public static bool HasMoreScans(string path, int maximum)
    {
        using var file = File.OpenRead(path);
        var buffer = new byte[BufferSize];
        var count = file.ReadAtLeast(buffer, JpegStart.Length, throwOnEndOfStream: false);

        if (!buffer.AsSpan(0, count).StartsWith(JpegStart))
        {
            return false;
        }

        var scans = 0;

        while (count > 1)
        {
            scans += buffer.AsSpan(0, count).Count(JpegScan);

            if (scans > maximum)
            {
                return true;
            }

            buffer[0] = buffer[count - 1];
            count = 1 + file.Read(buffer, 1, BufferSize - 1);
        }

        return false;
    }
}
