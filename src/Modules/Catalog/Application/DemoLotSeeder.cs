using System.Text.Json;
using BidHub.Catalog.Domain;
using BidHub.Catalog.Infrastructure;
using BidHub.Web;
using FluentValidation;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BidHub.Catalog.Application;

internal sealed record DemoLot(
    string Key,
    string Title,
    string Description,
    string Category,
    Dictionary<string, JsonElement> Attributes,
    long StartPriceCents,
    double StartsInHours,
    double DurationHours,
    string Photo,
    string? NormalMap);

internal sealed class DemoLotSeeder(
    LotStore lots,
    LotService lotService,
    PhotoService photos,
    ModerationService moderation,
    IValidator<CreateLotRequest> validator,
    IOptions<CatalogModuleOptions> options,
    IHostEnvironment environment,
    TimeProvider timeProvider,
    ILogger<DemoLotSeeder> logger)
{
    public const string FileName = "lots.json";

    private const string ExpiredReason = "The start time has passed.";

    private static readonly TimeSpan StartStep = TimeSpan.FromMinutes(15);

    private readonly string _folder = Path.GetFullPath(options.Value.DemoLotsPath, environment.ContentRootPath);

    public async Task SeedAsync(Guid sellerId, Guid moderatorId, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment())
        {
            throw new InvalidOperationException("Demo lots are added only in Development.");
        }

        await using var file = File.OpenRead(Path.Combine(_folder, FileName));
        var catalogue = await JsonSerializer.DeserializeAsync<DemoLot[]>(
            file, JsonSerializerOptions.Web, cancellationToken) ?? [];
        var added = 0;

        foreach (var demo in catalogue)
        {
            if (!await KeepExistingAsync(demo.Key, moderatorId, cancellationToken))
            {
                await AddAsync(demo, sellerId, moderatorId, cancellationToken);
                added++;
            }
        }

        logger.LogInformation("Added {Added} of {Total} demo lots, the rest have not started yet", added, catalogue.Length);
    }

    private async Task<bool> KeepExistingAsync(string key, Guid moderatorId, CancellationToken cancellationToken)
    {
        var isKept = false;

        foreach (var lot in await lots.ListDemoAsync(key, cancellationToken))
        {
            if (lot.StartsAt > timeProvider.GetUtcNow() && !lot.IsEditable)
            {
                if (lot.Status == LotStatus.InReview)
                {
                    Require(await moderation.ApproveAsync(lot.Id, moderatorId, lot.Submission, cancellationToken));
                }

                isKept = true;
            }
            else if (lot.Status != LotStatus.Scheduled)
            {
                await DeleteUnfinishedAsync(lot, moderatorId, cancellationToken);
            }
        }

        return isKept;
    }

    private async Task DeleteUnfinishedAsync(Lot lot, Guid moderatorId, CancellationToken cancellationToken)
    {
        if (lot.Status == LotStatus.InReview)
        {
            Require(await moderation.ReturnAsync(
                lot.Id, moderatorId, lot.Submission, ExpiredReason, cancellationToken));
        }

        var current = Require(await lotService.FindOwnAsync(lot.Id, lot.SellerId, cancellationToken));

        if (await lotService.DeleteAsync(lot.Id, lot.SellerId, current.Version, cancellationToken) is { } error)
        {
            throw Refused(error);
        }
    }

    private async Task AddAsync(DemoLot demo, Guid sellerId, Guid moderatorId, CancellationToken cancellationToken)
    {
        var startsAt = GetStart(timeProvider.GetUtcNow().AddHours(demo.StartsInHours));
        var request = new CreateLotRequest(
            demo.Title,
            demo.Category,
            demo.Description,
            demo.Attributes,
            demo.StartPriceCents,
            startsAt,
            startsAt.AddHours(demo.DurationHours));
        await validator.ValidateAndThrowAsync(request, cancellationToken);
        var normalMap = demo.NormalMap is null
            ? null
            : await File.ReadAllBytesAsync(Path.Combine(_folder, demo.NormalMap), cancellationToken);
        await using var photo = File.OpenRead(Path.Combine(_folder, demo.Photo));

        var lot = await lotService.CreateAsync(sellerId, request, cancellationToken, demo.Key);
        lot = Require(await photos.UploadAsync(lot.Id, sellerId, photo, cancellationToken, normalMap));
        Require(await lotService.SubmitAsync(lot.Id, sellerId, lot.Version, cancellationToken));
        Require(await moderation.ApproveAsync(lot.Id, moderatorId, submission: 1, cancellationToken));
    }

    private static DateTimeOffset GetStart(DateTimeOffset time) =>
        new(time.Ticks - (time.Ticks % StartStep.Ticks) + StartStep.Ticks, TimeSpan.Zero);

    private static T Require<T>(ApiResult<T> result)
        where T : class => result.Value ?? throw Refused(result.Error!);

    private static InvalidOperationException Refused(ApiError error) =>
        new($"A demo lot was refused: {JsonSerializer.Serialize(error)}");
}
