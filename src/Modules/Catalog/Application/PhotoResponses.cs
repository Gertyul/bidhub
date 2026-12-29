using System.Globalization;
using BidHub.Catalog.Domain;
using BidHub.Web;

namespace BidHub.Catalog.Application;

internal sealed record PhotoResponse(Guid Id, PhotoSourceResponse[] Sources)
{
    public static PhotoResponse[] Public(Guid lotId, IEnumerable<LotPhoto> photos, string baseUrl) =>
        From(photos, $"{baseUrl.TrimEnd('/')}{ApiRoutes.Prefix}/lots/{lotId}");

    public static PhotoResponse[] Own(Lot lot) => From(lot.Photos, $"{ApiRoutes.Prefix}/lots/mine/{lot.Id}");

    public static PhotoResponse[] InReview(Lot lot) =>
        From(lot.Photos, $"{ApiRoutes.Prefix}/moderation/lots/{lot.Id}");

    private static PhotoResponse[] From(IEnumerable<LotPhoto> photos, string lotUrl) =>
    [
        .. photos.Select(photo => new PhotoResponse(
            photo.Id,
            [
                .. photo.Sizes.Select(size => new PhotoSourceResponse(
                    string.Create(CultureInfo.InvariantCulture, $"{lotUrl}/photos/{photo.Id}/{size.LongEdge}"),
                    size.Width,
                    size.Height)),
            ])),
    ];
}

internal sealed record PhotoSourceResponse(string Url, int Width, int Height);
