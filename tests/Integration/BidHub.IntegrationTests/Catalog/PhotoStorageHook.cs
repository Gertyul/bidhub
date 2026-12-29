using BidHub.Catalog.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace BidHub.IntegrationTests.Catalog;

internal sealed class PhotoStorageHook
{
    public Func<Guid, Task> BeforeWrite { get; set; } = _ => Task.CompletedTask;

    public void Install(IServiceCollection services)
    {
        services.AddSingleton<LocalPhotoStorage>();
        services.AddSingleton<IPhotoStorage>(provider =>
            new Storage(provider.GetRequiredService<LocalPhotoStorage>(), this));
    }

    private sealed class Storage(LocalPhotoStorage inner, PhotoStorageHook hook) : IPhotoStorage
    {
        public async Task WriteAsync(
            Guid photoId,
            int longEdge,
            ReadOnlyMemory<byte> content,
            CancellationToken cancellationToken)
        {
            await hook.BeforeWrite(photoId);
            await inner.WriteAsync(photoId, longEdge, content, cancellationToken);
        }

        public Task WriteNormalMapAsync(
            Guid photoId,
            ReadOnlyMemory<byte> content,
            CancellationToken cancellationToken) => inner.WriteNormalMapAsync(photoId, content, cancellationToken);

        public Stream? OpenNormalMap(Guid photoId) => inner.OpenNormalMap(photoId);

        public Stream? OpenRead(Guid photoId, int longEdge) => inner.OpenRead(photoId, longEdge);

        public void Delete(Guid photoId) => inner.Delete(photoId);
    }
}
