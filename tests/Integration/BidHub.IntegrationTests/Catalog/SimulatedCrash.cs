using BidHub.Catalog.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;
using MongoDB.Driver.Core.Events;

namespace BidHub.IntegrationTests.Catalog;

internal sealed class SimulatedCrash
{
    private static readonly HashSet<string> Writes = ["insert", "update", "delete", "findAndModify"];
    private static readonly HashSet<string> Commands = [.. Writes, "find", "aggregate"];

    private int _limit = int.MaxValue;
    private int _steps;

    public int Steps => _steps;

    public Func<Guid, Task> BeforeWrite { get; set; } = _ => Task.CompletedTask;

    public void After(int steps)
    {
        _steps = 0;
        _limit = steps;
    }

    public void Recover() => _limit = int.MaxValue;

    public void Install(IServiceCollection services)
    {
        services.AddSingleton<IMongoClient>(provider =>
        {
            var settings = MongoClientSettings.FromConnectionString(
                provider.GetRequiredService<IConfiguration>().GetConnectionString("Mongo"));
            settings.ClusterConfigurator = cluster => cluster.Subscribe<CommandStartedEvent>(command =>
            {
                if (Commands.Contains(command.CommandName))
                {
                    Pass(Writes.Contains(command.CommandName));
                }
            });

            return new MongoClient(settings);
        });
        services.AddSingleton<LocalPhotoStorage>();
        services.AddSingleton<IPhotoStorage>(provider =>
            new Storage(provider.GetRequiredService<LocalPhotoStorage>(), this));
    }

    private void Pass(bool isStep)
    {
        if (_steps >= _limit)
        {
            throw new InvalidOperationException("The process has crashed.");
        }

        if (isStep)
        {
            _steps++;
        }
    }

    private sealed class Storage(LocalPhotoStorage inner, SimulatedCrash crash) : IPhotoStorage
    {
        public async Task WriteAsync(
            Guid photoId,
            int longEdge,
            ReadOnlyMemory<byte> content,
            CancellationToken cancellationToken)
        {
            await crash.BeforeWrite(photoId);
            crash.Pass(isStep: true);
            await inner.WriteAsync(photoId, longEdge, content, cancellationToken);
        }

        public Task WriteNormalMapAsync(
            Guid photoId,
            ReadOnlyMemory<byte> content,
            CancellationToken cancellationToken) => inner.WriteNormalMapAsync(photoId, content, cancellationToken);

        public Stream? OpenNormalMap(Guid photoId) => inner.OpenNormalMap(photoId);

        public Stream? OpenRead(Guid photoId, int longEdge) => inner.OpenRead(photoId, longEdge);

        public void Delete(Guid photoId)
        {
            crash.Pass(isStep: true);
            inner.Delete(photoId);
        }
    }
}
