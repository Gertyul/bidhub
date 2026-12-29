using System.Diagnostics;
using System.Net;
using System.Text.Json;
using BidHub.Catalog;
using BidHub.Catalog.Application;
using BidHub.Catalog.Domain;
using BidHub.Catalog.Infrastructure;
using BidHub.Identity.Domain;
using BidHub.IntegrationTests.Identity;
using BidHub.IntegrationTests.Protection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using NetVips;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

public sealed class PhotoConsistencyTests(CatalogDatabaseFixture stores)
{
    private static readonly Dictionary<string, string> ShortChecks = new()
    {
        ["Catalog:Photos:CheckDelay"] = "00:00:02",
        ["Catalog:Photos:CommitTimeout"] = "00:00:00.5",
    };

    [Fact]
    public async Task Parallel_uploads_never_exceed_ten_photos()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateLotAsync(seller);

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 12).Select(_ => api.UploadAsync(seller, lot, TestPhotos.Small)));

        Assert.Equal(10, responses.Count(response => response.IsSuccessStatusCode));

        foreach (var response in responses.Where(response => !response.IsSuccessStatusCode))
        {
            await response.AssertProblemAsync(HttpStatusCode.Conflict, "too_many_photos");
        }

        Assert.Equal(
            CatalogApi.PhotoIds(await api.ReadOwnAsync(seller, lot)).Order(), api.ReadStoredPhotoIds());
        Assert.All(await ReadFilesAsync(api), file => Assert.Equal((PhotoFileState.Attached, null), (file.State, file.CheckAt)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Upload_racing_with_submission_or_deletion_leaves_no_broken_photo(bool isDeletion)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);

        for (var round = 0; round < 10; round++)
        {
            var lot = await api.CreateReadyLotAsync(seller);
            var upload = api.UploadAsync(seller, lot, TestPhotos.Small);
            await Task.Delay(round * 5, TestContext.Current.CancellationToken);
            using var other = isDeletion ? await api.DeleteAsync(seller, lot) : await api.SubmitAsync(seller, lot);
            using var uploaded = await upload;
            Assert.Contains(uploaded.StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.NotFound });
            Assert.True(uploaded.IsSuccessStatusCode != other.IsSuccessStatusCode);
        }

        var lots = await api.Lots.Find(_ => true).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(lots.SelectMany(lot => lot.Photos).Select(photo => photo.Id).Order(), api.ReadStoredPhotoIds());
        Assert.Equal(api.ReadStoredPhotoIds(), (await ReadFilesAsync(api)).Select(file => file.Id).Order());
    }

    [Fact]
    public async Task Upload_that_outlives_its_check_loses_to_the_worker()
    {
        var hook = new PhotoStorageHook();
        await using var api = await CatalogApi.StartAsync(stores, settings: ShortChecks, configureServices: hook.Install);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateLotAsync(seller);
        await using var worker = api.StartWorker();
        hook.BeforeWrite = id => WaitForAsync(
            api, files => files.Any(file => file.Id == id && file.State == PhotoFileState.Deleting));

        using var response = await api.UploadAsync(seller, lot, TestPhotos.Small);

        await response.AssertProblemAsync(HttpStatusCode.ServiceUnavailable, "upload_expired");
        Assert.Empty(CatalogApi.PhotoIds(await api.ReadOwnAsync(seller, lot)));
        Assert.Empty(api.ReadStoredPhotoIds());
        Assert.Empty(await ReadFilesAsync(api));
    }

    [Fact]
    public async Task Upload_that_stalls_after_winning_cannot_add_a_deleted_photo()
    {
        await using var api = await CatalogApi.StartAsync(stores, settings: ShortChecks);
        var seller = api.NewToken(Role.Seller);
        var lot = await ReadLotAsync(api, await api.CreateLotAsync(seller));
        var steps = new UploadSteps(api, lot);
        await steps.RunAsync(3);
        var window = steps.Window!;
        await using var worker = api.StartWorker();
        await WaitForAsync(api, files => files.Count == 0);

        await steps.RunAsync(4);

        Assert.NotNull(window.ClosesAt);
        Assert.Null(steps.Updated);
        Assert.Empty((await ReadLotAsync(api, lot.Id))!.Photos);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    public async Task Crash_after_any_upload_step_is_repaired(int steps, bool isKept)
    {
        var crash = new SimulatedCrash();
        await using var api = await CatalogApi.StartAsync(stores, settings: ShortChecks, configureServices: crash.Install);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateLotAsync(seller);

        crash.After(steps);
        using var response = await api.UploadAsync(seller, lot, TestPhotos.Small);
        Assert.Equal(steps, crash.Steps);
        crash.Recover();

        await AssertRepairedAsync(api, CatalogApi.Id(lot), isKept ? 1 : 0);
    }

    [Theory]
    [InlineData(false, 1, true)]
    [InlineData(false, 2, false)]
    [InlineData(false, 3, false)]
    [InlineData(false, 4, false)]
    [InlineData(false, 5, false)]
    [InlineData(true, 1, true)]
    [InlineData(true, 2, false)]
    [InlineData(true, 3, false)]
    [InlineData(true, 4, false)]
    [InlineData(true, 5, false)]
    public async Task Crash_after_any_removal_step_is_repaired(bool isLotDeletion, int steps, bool isKept)
    {
        var crash = new SimulatedCrash();
        await using var api = await CatalogApi.StartAsync(stores, settings: ShortChecks, configureServices: crash.Install);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateReadyLotAsync(seller);

        crash.After(steps);
        using var response = isLotDeletion
            ? await api.DeleteAsync(seller, lot)
            : await api.RemovePhotoAsync(seller, lot, CatalogApi.PhotoIds(lot).Single());
        Assert.Equal(steps, crash.Steps);
        crash.Recover();

        await AssertRepairedAsync(api, CatalogApi.Id(lot), isKept ? 1 : 0);
    }

    [Fact]
    public async Task Files_written_after_the_first_deletion_are_deleted_later()
    {
        var crash = new SimulatedCrash();
        await using var api = await CatalogApi.StartAsync(stores, settings: ShortChecks, configureServices: crash.Install);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateLotAsync(seller);
        await using var worker = api.StartWorker();
        crash.BeforeWrite = async id =>
        {
            await WaitForAsync(api, files => files.Any(file => file.Id == id && file.State == PhotoFileState.Deleting));
            crash.After(1);
        };

        using var response = await api.UploadAsync(seller, lot, TestPhotos.Small);
        crash.Recover();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Single(api.ReadStoredPhotoIds());
        await WaitForAsync(api, files => files.Count == 0);
        Assert.Empty(api.ReadStoredPhotoIds());
    }

    [Fact]
    public async Task Worker_without_the_volume_forgets_nothing()
    {
        var crash = new SimulatedCrash();
        await using var api = await CatalogApi.StartAsync(stores, settings: ShortChecks, configureServices: crash.Install);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateReadyLotAsync(seller);
        crash.After(3);
        using var removed = await api.RemovePhotoAsync(seller, lot, CatalogApi.PhotoIds(lot).Single());
        crash.Recover();
        var logs = new CollectingLoggerProvider();
        var elsewhere = api.StoragePath + "-other";

        await using (api.StartWorker(logs, new() { ["Catalog:Photos:StoragePath"] = elsewhere }))
        {
            await EventuallyAsync(() => Task.FromResult(
                logs.Messages.Any(message => message.Contains("was not checked", StringComparison.Ordinal))));
        }

        Assert.Single(await ReadFilesAsync(api));
        Assert.False(Directory.Exists(elsewhere));
        await AssertRepairedAsync(api, CatalogApi.Id(lot), 0);
    }

    [Fact]
    public async Task Attaching_and_deleting_have_one_winner()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var files = api.Host.Services.GetRequiredService<PhotoFileStore>();
        var cancellation = TestContext.Current.CancellationToken;

        for (var round = 0; round < 50; round++)
        {
            var id = Guid.NewGuid();
            await files.RegisterAsync(id, Guid.NewGuid(), cancellation);
            var registered = await files.Documents.Find(file => file.Id == id).SingleAsync(cancellation);
            var attaching = files.TryStartAttachingAsync(id, cancellation);
            var deleting = files.TryStartDeletingAsync(registered, cancellation);
            await Task.WhenAll(attaching, deleting);

            Assert.True((await attaching is null) != (await deleting is null));
        }
    }

    [Fact]
    public async Task Failed_write_gives_503_and_changes_nothing()
    {
        var writes = 0;
        var hook = new PhotoStorageHook
        {
            BeforeWrite = _ => ++writes == 2
                ? throw new PhotoStorageException("Disk is full.", new IOException())
                : Task.CompletedTask,
        };
        await using var api = await CatalogApi.StartAsync(stores, configureServices: hook.Install);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.ReadOwnAsync(seller, await api.CreateLotAsync(seller));

        using var failed = await api.UploadAsync(seller, lot, TestPhotos.Small);

        await failed.AssertProblemAsync(HttpStatusCode.ServiceUnavailable, "photo_storage_unavailable");
        Assert.NotNull(failed.Headers.RetryAfter);
        Assert.Equal(lot.GetRawText(), (await api.ReadOwnAsync(seller, lot)).GetRawText());
        Assert.Empty(api.ReadStoredPhotoIds());
        Assert.Empty(await ReadFilesAsync(api));
        using var repeated = await api.UploadAsync(seller, lot, TestPhotos.Small);
        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
    }

    [Fact]
    public async Task Low_disk_space_stops_uploads_but_not_deletion()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateReadyLotAsync(seller);
        var storage = new Dictionary<string, string>
        {
            ["Catalog:Photos:MinimumFreeBytes"] = long.MaxValue.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        await using var full = await CatalogApi.StartAsync(stores, settings: storage);
        var other = await full.CreateLotAsync(seller);

        using var refused = await full.UploadAsync(seller, other, TestPhotos.Small);
        using var deleted = await full.DeleteAsync(seller, other);
        using var removed = await api.RemovePhotoAsync(seller, lot, CatalogApi.PhotoIds(lot).Single());

        await refused.AssertProblemAsync(HttpStatusCode.ServiceUnavailable, "photo_storage_unavailable");
        Assert.Empty(full.ReadIncomingFiles());
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);
    }

    [Fact]
    public async Task Worker_deletes_only_old_incoming_files()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var folder = Directory.CreateDirectory(Path.Combine(api.StoragePath, "incoming")).FullName;
        var abandoned = Path.Combine(folder, "abandoned");
        var current = Path.Combine(folder, "current");
        await File.WriteAllTextAsync(abandoned, "x", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(current, "x", TestContext.Current.CancellationToken);
        File.SetLastWriteTimeUtc(abandoned, DateTime.UtcNow.AddHours(-2));

        await using var worker = api.StartWorker();
        await EventuallyAsync(() => Task.FromResult(!File.Exists(abandoned)));

        Assert.Equal([current], api.ReadIncomingFiles());
    }

    [Fact]
    public async Task Disconnected_client_stops_receiving()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateLotAsync(seller);
        using var disconnect = new CancellationTokenSource();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/lots/{CatalogApi.Id(lot)}/photos");
        request.Content = new StreamContent(new EndlessStream());
        request.Headers.Authorization = new("Bearer", seller);

        var upload = api.Client.SendAsync(request, disconnect.Token);
        await EventuallyAsync(() => Task.FromResult(api.ReadIncomingFiles().Length == 1));
        await disconnect.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => upload);
        await EventuallyAsync(() => Task.FromResult(api.ReadIncomingFiles().Length == 0));
        Assert.Empty(await ReadFilesAsync(api));
    }

    [Fact]
    public async Task Client_that_disconnects_during_processing_leaves_nothing()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateLotAsync(seller);
        var photo = TestPhotos.NoisyPng(4000, 4000);
        using var disconnect = new CancellationTokenSource();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/lots/{CatalogApi.Id(lot)}/photos");
        request.Content = new ByteArrayContent(photo);
        request.Headers.Authorization = new("Bearer", seller);

        var upload = api.Client.SendAsync(request, disconnect.Token);
        await EventuallyAsync(() => Task.FromResult(
            api.ReadIncomingFiles().Any(path => new FileInfo(path).Length == photo.Length)), interval: 5);
        await disconnect.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => upload);
        await EventuallyAsync(() => Task.FromResult(api.ReadIncomingFiles().Length == 0));
        Assert.Empty(await ReadFilesAsync(api));
        Assert.Empty(CatalogApi.PhotoIds(await api.ReadOwnAsync(seller, lot)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancellation_interrupts_decoding(bool isJpeg)
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var processor = api.Host.Services.GetRequiredService<PhotoProcessor>();
        var path = Path.Combine(Directory.CreateDirectory(api.StoragePath).FullName, "large");
        await File.WriteAllBytesAsync(
            path,
            isJpeg ? TestPhotos.NoisyJpeg(7000, 7000) : TestPhotos.NoisyPng(7000, 7000),
            TestContext.Current.CancellationToken);
        var decoding = Stopwatch.StartNew();

        using (var reduced = Image.Thumbnail(path, 2560, height: 2560, noRotate: true))
        using (reduced.CopyMemory())
        {
            decoding.Stop();
        }

        using var cancellation = new CancellationTokenSource(decoding.Elapsed / 10);
        var cancelled = Stopwatch.StartNew();

        Assert.ThrowsAny<OperationCanceledException>(() => processor.Process(path, cancellation.Token));

        Assert.True(
            cancelled.Elapsed < decoding.Elapsed * 0.6,
            $"Cancelled after {cancelled.Elapsed}, decoding alone takes {decoding.Elapsed}.");
    }

    [Fact]
    public async Task Slow_sender_is_cut_off()
    {
        await using var api = await CatalogApi.StartAsync(
            stores, settings: new() { ["Catalog:Photos:ReceiveGracePeriod"] = "00:00:00.5" });
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateLotAsync(seller);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/lots/{CatalogApi.Id(lot)}/photos");
        request.Content = new StreamContent(new EndlessStream());
        request.Headers.Authorization = new("Bearer", seller);

        using var response = await api.Client.SendAsync(
            request, HttpCompletionOption.ResponseHeadersRead, TestContext.Current.CancellationToken);

        await response.AssertProblemAsync(HttpStatusCode.RequestTimeout, "upload_timeout");
        Assert.Empty(api.ReadIncomingFiles());
    }

    [Fact]
    public async Task Full_processing_queue_gives_503()
    {
        await using var api = await CatalogApi.StartAsync(stores, settings: new()
        {
            ["Catalog:Photos:MaximumProcessing"] = "1",
            ["Catalog:Photos:ProcessingQueue"] = "1",
        });
        var photo = TestPhotos.NoisyPng(3000, 3000);
        var uploads = Enumerable.Range(0, 8).Select(async _ =>
        {
            var seller = api.NewToken(Role.Seller);

            return await api.UploadAsync(seller, await api.CreateLotAsync(seller), photo);
        });

        var responses = await Task.WhenAll(uploads);

        Assert.Contains(responses, response => response.IsSuccessStatusCode);
        var refused = responses.Where(response => !response.IsSuccessStatusCode).ToArray();
        Assert.NotEmpty(refused);

        foreach (var response in refused)
        {
            await response.AssertProblemAsync(HttpStatusCode.ServiceUnavailable, "server_busy");
            Assert.NotNull(response.Headers.RetryAfter);
        }
    }

    [Fact]
    public async Task Failure_to_save_the_incoming_body_gives_503()
    {
        await using var api = await CatalogApi.StartAsync(stores);
        var seller = api.NewToken(Role.Seller);
        var lot = await api.CreateLotAsync(seller);
        Directory.CreateDirectory(api.StoragePath);
        await File.WriteAllTextAsync(
            Path.Combine(api.StoragePath, "incoming"), "x", TestContext.Current.CancellationToken);

        using var response = await api.UploadAsync(seller, lot, TestPhotos.Small);

        await response.AssertProblemAsync(HttpStatusCode.ServiceUnavailable, "photo_storage_unavailable");
        Assert.Empty(CatalogApi.PhotoIds(await api.ReadOwnAsync(seller, lot)));
    }

    [Fact]
    public async Task Simultaneous_work_is_limited()
    {
        using var gate = new PhotoGate(Options.Create(new CatalogModuleOptions
        {
            Photos = new PhotoOptions
            {
                MaximumProcessing = 1,
                ProcessingQueue = 1,
                MaximumReceiving = 2,
                MaximumReceivingPerSeller = 1,
            },
        }));
        var cancellation = TestContext.Current.CancellationToken;
        var seller = Guid.NewGuid();

        var processing = await gate.EnterProcessingAsync(cancellation);
        var queued = gate.EnterProcessingAsync(cancellation).AsTask();
        using var refused = await gate.EnterProcessingAsync(cancellation);
        Assert.False(refused.IsAcquired);
        Assert.False(queued.IsCompleted);
        processing.Dispose();
        using var next = await queued;
        Assert.True(next.IsAcquired);

        var first = await gate.EnterReceivingAsync(seller, cancellation);
        var sameSeller = gate.EnterReceivingAsync(seller, cancellation).AsTask();
        using var second = await gate.EnterReceivingAsync(Guid.NewGuid(), cancellation);
        var waiting = gate.EnterReceivingAsync(Guid.NewGuid(), cancellation).AsTask();
        Assert.True(first.IsAcquired && second.IsAcquired);
        Assert.False(sameSeller.IsCompleted || waiting.IsCompleted);
        first.Dispose();
        using var third = await waiting;
        Assert.True(third.IsAcquired);
    }

    private static async Task AssertRepairedAsync(CatalogApi api, Guid lotId, int expected)
    {
        await using var worker = api.StartWorker();
        await using var second = api.StartWorker();
        await WaitForAsync(api, files =>
            files.Count == expected && files.All(file => file is { State: PhotoFileState.Attached, CheckAt: null }));

        var photos = (await ReadLotAsync(api, lotId))?.Photos ?? [];
        Assert.Equal(expected, photos.Length);
        Assert.Equal(photos.Select(photo => photo.Id), api.ReadStoredPhotoIds());
        var storage = api.Host.Services.GetRequiredService<IPhotoStorage>();

        foreach (var photo in photos)
        {
            foreach (var size in photo.Sizes)
            {
                await using var file = storage.OpenRead(photo.Id, size.LongEdge);
                Assert.True(file?.Length > 0);
            }
        }
    }

    private static Task<List<PhotoFile>> ReadFilesAsync(CatalogApi api) =>
        api.Host.Services.GetRequiredService<PhotoFileStore>().Documents
            .Find(_ => true)
            .ToListAsync(TestContext.Current.CancellationToken);

    private static async Task<Lot> ReadLotAsync(CatalogApi api, JsonElement lot) =>
        (await ReadLotAsync(api, CatalogApi.Id(lot)))!;

    private static async Task<Lot?> ReadLotAsync(CatalogApi api, Guid id) =>
        await api.Lots.Find(lot => lot.Id == id).SingleOrDefaultAsync(TestContext.Current.CancellationToken);

    private static Task WaitForAsync(CatalogApi api, Func<List<PhotoFile>, bool> isReached) =>
        EventuallyAsync(async () => isReached(await ReadFilesAsync(api)));

    private static async Task EventuallyAsync(Func<Task<bool>> isReached, int interval = 100)
    {
        for (var attempt = 0; attempt < 30_000 / interval; attempt++)
        {
            if (await isReached())
            {
                return;
            }

            await Task.Delay(interval, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The expected state was not reached.");
    }

    private sealed class UploadSteps(CatalogApi api, Lot lot)
    {
        private readonly PhotoFileStore _files = api.Host.Services.GetRequiredService<PhotoFileStore>();
        private readonly LotStore _lots = api.Host.Services.GetRequiredService<LotStore>();
        private readonly IPhotoStorage _storage = api.Host.Services.GetRequiredService<IPhotoStorage>();
        private int _done;

        public LotPhoto Photo { get; } = new()
        {
            Id = Guid.NewGuid(),
            Sizes = [new LotPhotoSize { LongEdge = 320, Width = 320, Height = 320 }],
        };

        public CommitWindow? Window { get; private set; }

        public Lot? Updated { get; private set; }

        public async Task RunAsync(int until)
        {
            var cancellation = TestContext.Current.CancellationToken;
            Func<Task>[] steps =
            [
                () => _files.RegisterAsync(Photo.Id, lot.Id, cancellation),
                () => _storage.WriteAsync(Photo.Id, 320, new byte[] { 1 }, cancellation),
                async () =>
                {
                    Window = _files.GetWindow(await _files.TryStartAttachingAsync(Photo.Id, cancellation));
                },
                async () => Updated = await _lots.TryAddPhotoAsync(
                    lot.Id, lot.SellerId, Photo, Window!, DateTimeOffset.UtcNow, cancellation),
            ];

            for (; _done < until; _done++)
            {
                await steps[_done]();
            }
        }
    }

    private sealed class EndlessStream : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Delay(20, cancellationToken);
            buffer.Span[..100].Clear();

            return 100;
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Flush() => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
