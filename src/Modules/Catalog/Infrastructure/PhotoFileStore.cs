using BidHub.Catalog.Domain;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace BidHub.Catalog.Infrastructure;

internal sealed class PhotoFileStore
{
    public const string Name = "photo_files";

    private const string StateField = "state";
    private const string CheckAtField = "checkAt";

    private static readonly FilterDefinitionBuilder<PhotoFile> Filter = Builders<PhotoFile>.Filter;
    private static readonly PhotoFileState[] AttachedStates = [PhotoFileState.Attaching, PhotoFileState.Attached];
    private static readonly FilterDefinition<PhotoFile> HasCheck = Filter.Type(file => file.CheckAt, BsonType.DateTime);

    private readonly PhotoOptions _options;

    static PhotoFileStore() => BsonClassMap.TryRegisterClassMap<PhotoFile>(LotCollection.Configure);

    public PhotoFileStore(IMongoClient client, IOptions<CatalogModuleOptions> options)
    {
        _options = options.Value.Photos;
        Documents = client.GetDatabase(options.Value.MongoDatabase)
            .GetCollection<PhotoFile>(Name)
            .WithWriteConcern(WriteConcern.WMajority.With(journal: true));
    }

    public IMongoCollection<PhotoFile> Documents { get; }

    private BsonDocument NextCheck => new(
        "$add",
        new BsonArray { "$$NOW", (long)_options.CheckDelay.TotalMilliseconds });

    public Task CreateIndexesAsync(CancellationToken cancellationToken) =>
        Documents.Indexes.CreateOneAsync(
            new CreateIndexModel<PhotoFile>(
                Builders<PhotoFile>.IndexKeys.Ascending(file => file.CheckAt),
                new CreateIndexOptions<PhotoFile> { Name = "check_at", PartialFilterExpression = HasCheck }),
            cancellationToken: cancellationToken);

    public Task RegisterAsync(Guid id, Guid lotId, CancellationToken cancellationToken) =>
        Documents.UpdateOneAsync(
            file => file.Id == id,
            Set(new BsonDocument
            {
                ["lotId"] = new BsonBinaryData(lotId, GuidRepresentation.Standard),
                [StateField] = nameof(PhotoFileState.Uploading),
                [CheckAtField] = NextCheck,
            }),
            new UpdateOptions { IsUpsert = true },
            cancellationToken);

    public Task<PhotoFile?> TryStartAttachingAsync(Guid id, CancellationToken cancellationToken) =>
        TryUpdateAsync(
            Filter.Eq(file => file.Id, id) & Filter.Eq(file => file.State, PhotoFileState.Uploading),
            Set(new BsonDocument
            {
                [StateField] = nameof(PhotoFileState.Attaching),
                [CheckAtField] = NextCheck,
            }),
            cancellationToken);

    public Task<PhotoFile?> TryConfirmAsync(PhotoFile file, CancellationToken cancellationToken) =>
        TryUpdateAsync(
            Unchanged(file) & Filter.In(x => x.State, AttachedStates),
            Set(new BsonDocument
            {
                [StateField] = nameof(PhotoFileState.Attached),
                [CheckAtField] = "$$REMOVE",
            }),
            cancellationToken);

    public async Task<CommitWindow> ScheduleCheckAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        PhotoFile? earliest = null;

        foreach (var id in ids)
        {
            var file = await TryUpdateAsync(
                Filter.Eq(x => x.Id, id) & Filter.In(x => x.State, AttachedStates),
                Set(new BsonDocument(CheckAtField, NextCheck)),
                cancellationToken);
            earliest ??= file;
        }

        return GetWindow(earliest);
    }

    public Task<PhotoFile?> TryStartDeletingAsync(Guid id, CancellationToken cancellationToken) =>
        TryUpdateAsync(
            Filter.Eq(file => file.Id, id) & Filter.Ne(file => file.State, PhotoFileState.Deleting),
            Set(new BsonDocument
            {
                [StateField] = nameof(PhotoFileState.Deleting),
                [CheckAtField] = NextCheck,
            }),
            cancellationToken);

    public Task<PhotoFile?> TryStartDeletingAsync(PhotoFile file, CancellationToken cancellationToken) =>
        TryUpdateAsync(
            Unchanged(file) & Filter.Eq(x => x.State, file.State),
            Set(new BsonDocument(StateField, nameof(PhotoFileState.Deleting))),
            cancellationToken);

    public Task<PhotoFile?> ClaimNextCheckAsync(CancellationToken cancellationToken) =>
        TryUpdateAsync(
            HasCheck & new BsonDocument("$expr", new BsonDocument("$lte", new BsonArray { $"${CheckAtField}", "$$NOW" })),
            Set(new BsonDocument(CheckAtField, NextCheck)),
            cancellationToken,
            Builders<PhotoFile>.Sort.Ascending(file => file.CheckAt));

    public Task ForgetAsync(Guid id, CancellationToken cancellationToken) =>
        Documents.DeleteOneAsync(
            file => file.Id == id && file.State == PhotoFileState.Deleting,
            cancellationToken);

    public CommitWindow GetWindow(PhotoFile? file) => new(
        file?.CheckAt - (_options.CheckDelay - _options.CommitTimeout),
        _options.CommitTimeout);

    private static PipelineUpdateDefinition<PhotoFile> Set(BsonDocument fields) =>
        new(new BsonDocumentStagePipelineDefinition<PhotoFile, PhotoFile>([new BsonDocument("$set", fields)]));

    private static FilterDefinition<PhotoFile> Unchanged(PhotoFile file) =>
        Filter.Eq(x => x.Id, file.Id) & Filter.Eq(x => x.CheckAt, file.CheckAt);

    private async Task<PhotoFile?> TryUpdateAsync(
        FilterDefinition<PhotoFile> filter,
        UpdateDefinition<PhotoFile> update,
        CancellationToken cancellationToken,
        SortDefinition<PhotoFile>? sort = null) =>
        await Documents.FindOneAndUpdateAsync(
            filter,
            update,
            new FindOneAndUpdateOptions<PhotoFile> { ReturnDocument = ReturnDocument.After, Sort = sort },
            cancellationToken);
}
