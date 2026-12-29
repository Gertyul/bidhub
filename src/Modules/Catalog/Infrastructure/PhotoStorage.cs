using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace BidHub.Catalog.Infrastructure;

internal sealed class PhotoStorageException(string message, Exception innerException)
    : Exception(message, innerException);

internal interface IPhotoStorage
{
    Task WriteAsync(Guid photoId, int longEdge, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    Stream? OpenRead(Guid photoId, int longEdge);

    void Delete(Guid photoId);
}

internal sealed class LocalPhotoStorage(PhotoDirectory directory) : IPhotoStorage
{
    public async Task WriteAsync(
        Guid photoId,
        int longEdge,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken)
    {
        try
        {
            directory.Prepare();
            Directory.CreateDirectory(GetFolder(photoId));
            await using var file = new FileStream(
                GetPath(photoId, longEdge), FileMode.Create, FileAccess.Write, FileShare.None);
            await file.WriteAsync(content, cancellationToken);
            file.Flush(flushToDisk: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new PhotoStorageException($"Photo {photoId} was not saved.", exception);
        }
    }

    public Stream? OpenRead(Guid photoId, int longEdge)
    {
        try
        {
            return new FileStream(
                GetPath(photoId, longEdge), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public void Delete(Guid photoId)
    {
        try
        {
            directory.EnsurePrepared();
            Directory.Delete(GetFolder(photoId), recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new PhotoStorageException($"Photo {photoId} was not deleted.", exception);
        }
    }

    private string GetFolder(Guid photoId)
    {
        var name = photoId.ToString("N");

        return Path.Combine(directory.Photos, name[^2..], name);
    }

    private string GetPath(Guid photoId, int longEdge) =>
        Path.Combine(GetFolder(photoId), $"{longEdge.ToString(CultureInfo.InvariantCulture)}.webp");
}

internal sealed class PhotoDirectory
{
    private const string Marker = "bidhub-photos";

    private readonly string _root;

    public PhotoDirectory(IOptions<CatalogModuleOptions> options, IHostEnvironment environment)
    {
        _root = Path.GetFullPath(options.Value.Photos.StoragePath, environment.ContentRootPath);
        Photos = Path.Combine(_root, "photos");
        Incoming = Path.Combine(_root, "incoming");
    }

    public string Photos { get; }

    public string Incoming { get; }

    private string MarkerPath => Path.Combine(_root, Marker);

    public void Prepare()
    {
        if (!File.Exists(MarkerPath))
        {
            Directory.CreateDirectory(_root);
            using var marker = new FileStream(
                MarkerPath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        }
    }

    public void EnsurePrepared()
    {
        if (!File.Exists(MarkerPath))
        {
            throw new IOException($"'{_root}' is not the photo storage: it has no '{Marker}' file.");
        }
    }

    public long GetFreeBytes()
    {
        Prepare();

        return new DriveInfo(_root).AvailableFreeSpace;
    }
}
