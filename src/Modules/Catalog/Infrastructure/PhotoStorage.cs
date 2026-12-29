using System.Globalization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace BidHub.Catalog.Infrastructure;

internal sealed class PhotoStorageException(string message, Exception innerException)
    : Exception(message, innerException);

internal interface IPhotoStorage
{
    Task WriteAsync(Guid photoId, int longEdge, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    Task WriteNormalMapAsync(Guid photoId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    Stream? OpenRead(Guid photoId, int longEdge);

    Stream? OpenNormalMap(Guid photoId);

    void Delete(Guid photoId);
}

internal sealed class LocalPhotoStorage(PhotoDirectory directory) : IPhotoStorage
{
    private const string NormalMap = "normal";

    public Task WriteAsync(
        Guid photoId,
        int longEdge,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken) =>
        WriteAsync(photoId, GetName(longEdge), content, cancellationToken);

    public Task WriteNormalMapAsync(
        Guid photoId,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken) =>
        WriteAsync(photoId, NormalMap, content, cancellationToken);

    public Stream? OpenRead(Guid photoId, int longEdge) => OpenRead(photoId, GetName(longEdge));

    public Stream? OpenNormalMap(Guid photoId) => OpenRead(photoId, NormalMap);

    private async Task WriteAsync(
        Guid photoId,
        string name,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken)
    {
        try
        {
            directory.Prepare();
            Directory.CreateDirectory(GetFolder(photoId));
            await using var file = new FileStream(
                GetPath(photoId, name), FileMode.Create, FileAccess.Write, FileShare.None);
            await file.WriteAsync(content, cancellationToken);
            file.Flush(flushToDisk: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new PhotoStorageException($"Photo {photoId} was not saved.", exception);
        }
    }

    private Stream? OpenRead(Guid photoId, string name)
    {
        try
        {
            return new FileStream(
                GetPath(photoId, name), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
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

    private string GetPath(Guid photoId, string name) => Path.Combine(GetFolder(photoId), $"{name}.webp");

    private static string GetName(int longEdge) => longEdge.ToString(CultureInfo.InvariantCulture);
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
