using System.Buffers;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BidHub.Catalog.Infrastructure;

internal sealed class IncomingPhoto(string path, ILogger logger) : IDisposable
{
    public string Path { get; } = path;

    public void Dispose()
    {
        try
        {
            File.Delete(Path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "Incoming photo {Path} was not deleted, Worker will delete it", Path);
        }
    }
}

internal sealed class IncomingPhotos(
    PhotoDirectory directory,
    IOptions<CatalogModuleOptions> options,
    ILogger<IncomingPhotos> logger)
{
    private const int BufferSize = 81_920;

    private readonly PhotoOptions _options = options.Value.Photos;

    public bool HasFreeSpace()
    {
        try
        {
            return directory.GetFreeBytes() >= _options.MinimumFreeBytes;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogError(exception, "Photo storage is not available");

            return false;
        }
    }

    public async Task<IncomingPhoto?> ReceiveAsync(Stream body, CancellationToken cancellationToken)
    {
        var photo = new IncomingPhoto(Path.Combine(directory.Incoming, Guid.NewGuid().ToString("N")), logger);

        try
        {
            if (await CopyAsync(body, photo.Path, cancellationToken))
            {
                return photo;
            }
        }
        catch
        {
            photo.Dispose();
            throw;
        }

        photo.Dispose();

        return null;
    }

    public void DeleteAbandoned()
    {
        if (!Directory.Exists(directory.Incoming))
        {
            return;
        }

        var oldest = DateTime.UtcNow - _options.IncomingRetention;

        foreach (var path in Directory.EnumerateFiles(directory.Incoming))
        {
            if (File.GetLastWriteTimeUtc(path) < oldest)
            {
                new IncomingPhoto(path, logger).Dispose();
            }
        }
    }

    private async Task<bool> CopyAsync(Stream body, string path, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_options.ReceiveGracePeriod);
        var elapsed = Stopwatch.StartNew();
        var buffer = ArrayPool<byte>.Shared.Rent(BufferSize);

        try
        {
            await using var file = Store(() =>
            {
                Directory.CreateDirectory(directory.Incoming);

                return new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Delete, bufferSize: 0);
            });
            long total = 0;

            while (await body.ReadAsync(buffer, timeout.Token) is var count and > 0)
            {
                total += count;

                if (total > _options.MaximumFileBytes)
                {
                    return false;
                }

                Store(() =>
                {
                    file.Write(buffer, 0, count);

                    return true;
                });
                timeout.CancelAfter(GetRemainingTime(total, elapsed.Elapsed));
            }

            return true;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private TimeSpan GetRemainingTime(long received, TimeSpan elapsed)
    {
        var allowed = _options.ReceiveGracePeriod
            + TimeSpan.FromSeconds((double)received / _options.MinimumBytesPerSecond);
        var limit = allowed < _options.ReceiveTimeout ? allowed : _options.ReceiveTimeout;

        return limit > elapsed ? limit - elapsed : TimeSpan.Zero;
    }

    private static T Store<T>(Func<T> write)
    {
        try
        {
            return write();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new PhotoStorageException("The incoming photo was not saved.", exception);
        }
    }
}
