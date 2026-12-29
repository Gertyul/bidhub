using System.Globalization;
using BidHub.Catalog.Domain;
using BidHub.Web;
using Microsoft.AspNetCore.Http;

namespace BidHub.Catalog.Application;

internal static class PhotoError
{
    private static readonly TimeSpan ShortPause = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan LongPause = TimeSpan.FromMinutes(1);

    public static readonly ApiError NotFound = new(
        StatusCodes.Status404NotFound, "photo_not_found", "The photo does not exist.");

    public static readonly ApiError TooMany = new(
        StatusCodes.Status409Conflict,
        "too_many_photos",
        $"A lot can have at most {LotPhoto.MaximumPerLot} photos.");

    public static readonly ApiError UnsupportedType = new(
        StatusCodes.Status415UnsupportedMediaType,
        "photo_type_not_supported",
        "The file must be a JPEG, PNG or WebP image.");

    public static readonly ApiError Damaged = new(
        StatusCodes.Status422UnprocessableEntity, "photo_damaged", "The image is damaged or incomplete.");

    public static readonly ApiError Animated = new(
        StatusCodes.Status422UnprocessableEntity, "photo_animated", "Animated images are not supported.");

    public static readonly ApiError TooSlow = new(
        StatusCodes.Status422UnprocessableEntity,
        "photo_too_complex",
        "The image takes too long to process. Save it again as a regular JPEG and try once more.");

    public static readonly ApiError ReceiveTimeout = new(
        StatusCodes.Status408RequestTimeout, "upload_timeout", "The upload took too long. Try again.");

    public static readonly ApiError Busy = new(
        StatusCodes.Status503ServiceUnavailable, "server_busy", "The server is busy. Try again in a few seconds.")
    {
        RetryAfter = ShortPause,
    };

    public static readonly ApiError Expired = new(
        StatusCodes.Status503ServiceUnavailable, "upload_expired", "The photo was not saved in time. Try again.")
    {
        RetryAfter = ShortPause,
    };

    public static readonly ApiError StorageUnavailable = new(
        StatusCodes.Status503ServiceUnavailable,
        "photo_storage_unavailable",
        "Photos cannot be saved right now. Try again later.")
    {
        RetryAfter = LongPause,
    };

    public static ApiError TooLarge(PhotoOptions options) => new(
        StatusCodes.Status413PayloadTooLarge,
        "payload_too_large",
        string.Create(
            CultureInfo.InvariantCulture,
            $"The photo must be at most {options.MaximumFileBytes / (1024 * 1024)} MB."));

    public static ApiError TooManyPixels(PhotoOptions options) => new(
        StatusCodes.Status422UnprocessableEntity,
        "photo_too_many_pixels",
        string.Create(
            CultureInfo.InvariantCulture,
            $"The image must have at most {options.MaximumPixels / 1_000_000} megapixels and {options.MaximumSide} pixels per side."));

    public static ApiError TooSmall(PhotoOptions options) => new(
        StatusCodes.Status422UnprocessableEntity,
        "photo_too_small",
        string.Create(
            CultureInfo.InvariantCulture,
            $"Each side of the image must be at least {options.MinimumSide} pixels."));
}
