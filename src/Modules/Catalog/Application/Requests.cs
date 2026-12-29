using System.Text.Json;

namespace BidHub.Catalog.Application;

internal interface ILotContent
{
    string Title { get; }

    string? Description { get; }

    string Category { get; }

    Dictionary<string, JsonElement>? Attributes { get; }

    long? StartPriceCents { get; }

    DateTimeOffset? StartsAt { get; }

    DateTimeOffset? EndsAt { get; }
}

internal sealed record CreateLotRequest(
    string Title,
    string Category,
    string? Description = null,
    Dictionary<string, JsonElement>? Attributes = null,
    long? StartPriceCents = null,
    DateTimeOffset? StartsAt = null,
    DateTimeOffset? EndsAt = null) : ILotContent;

internal sealed record UpdateLotRequest(
    long Version,
    string Title,
    string Category,
    string? Description = null,
    Dictionary<string, JsonElement>? Attributes = null,
    long? StartPriceCents = null,
    DateTimeOffset? StartsAt = null,
    DateTimeOffset? EndsAt = null) : ILotContent;

internal sealed record SubmitLotRequest(long Version);

internal sealed record OrderPhotosRequest(long Version, Guid[] PhotoIds);

internal sealed record ApproveLotRequest(int Submission);

internal sealed record ReturnLotRequest(int Submission, string Reason);
