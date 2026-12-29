using System.Security.Claims;
using BidHub.Catalog.Application;
using BidHub.Catalog.Infrastructure;
using BidHub.Web;
using BidHub.Web.Authorization;
using BidHub.Web.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BidHub.Catalog.Endpoints;

internal static class PhotoEndpoints
{
    private const string Photo = "/{id:guid}/photos/{photoId:guid}/{longEdge:int}";

    public static void Map(IEndpointRouteBuilder routes)
    {
        var options = GetOptions(routes.ServiceProvider);

        LimitViews(routes.MapGet($"/lots{Photo}", ViewPublicAsync))
            .WithMetadata(new DisableCorsAttribute());
        LimitViews(routes.MapGet("/lots/{id:guid}/photos/{photoId:guid}/normal", ViewNormalMapAsync))
            .WithMetadata(new DisableCorsAttribute());
        LimitViews(routes.MapGet($"/lots/mine{Photo}", ViewOwnAsync))
            .RequireAuthorization(AccessPolicies.Seller);
        LimitViews(routes.MapGet($"/moderation/lots{Photo}", ViewInReviewAsync))
            .RequireAuthorization(AccessPolicies.Moderator);

        var own = routes.MapGroup("/lots/{id:guid}/photos").RequireAuthorization(AccessPolicies.Seller);
        own.MapPost("/", UploadAsync).WithMetadata(new BodyLimit(options.MaximumFileBytes));
        own.MapPut("/order", OrderAsync);
        own.MapDelete("/{photoId:guid}", RemoveAsync);
    }

    private static PhotoOptions GetOptions(IServiceProvider services) =>
        services.GetRequiredService<IOptions<CatalogModuleOptions>>().Value.Photos;

    private static RouteHandlerBuilder LimitViews(RouteHandlerBuilder endpoint) =>
        endpoint.LimitByClientIp("photo-view", services => GetOptions(services).ViewsPerClientIp, replacesApiLimit: true);

    private static async Task<IResult> UploadAsync(
        Guid id,
        HttpContext context,
        PhotoService photos,
        IRateLimiter limiter,
        CancellationToken cancellationToken)
    {
        var sellerId = context.User.GetUserId();
        var decision = await limiter.AcquireAsync(
            "photo-upload",
            GetOptions(context.RequestServices).UploadsPerSeller,
            sellerId.ToString("N"));

        return decision.IsAllowed
            ? (await photos.UploadAsync(id, sellerId, context.Request.Body, cancellationToken)).ToHttpResult()
            : RetryableProblem.RateLimited(decision.RetryAfter);
    }

    private static async Task<IResult> OrderAsync(
        Guid id,
        OrderPhotosRequest request,
        ClaimsPrincipal principal,
        PhotoService photos,
        CancellationToken cancellationToken) =>
        (await photos.OrderAsync(id, principal.GetUserId(), request, cancellationToken)).ToHttpResult();

    private static async Task<IResult> RemoveAsync(
        Guid id,
        Guid photoId,
        long version,
        ClaimsPrincipal principal,
        PhotoService photos,
        CancellationToken cancellationToken) =>
        (await photos.RemoveAsync(id, principal.GetUserId(), version, photoId, cancellationToken)).ToHttpResult();

    private static async Task<IResult> ViewPublicAsync(
        Guid id,
        Guid photoId,
        int longEdge,
        LotStore lots,
        IPhotoStorage storage,
        ILogger<PhotoFileResult> logger,
        CancellationToken cancellationToken) =>
        await lots.HasPublicPhotoAsync(id, photoId, longEdge, cancellationToken)
            ? Open(storage, logger, photoId, longEdge, isPublic: true)
            : PhotoError.NotFound.ToProblem();

    private static async Task<IResult> ViewNormalMapAsync(
        Guid id,
        Guid photoId,
        LotStore lots,
        IPhotoStorage storage,
        CancellationToken cancellationToken) =>
        await lots.HasPublicNormalMapAsync(id, photoId, cancellationToken)
            && storage.OpenNormalMap(photoId) is { } content
            ? new PhotoFileResult(content, isPublic: true)
            : PhotoError.NotFound.ToProblem();

    private static async Task<IResult> ViewOwnAsync(
        Guid id,
        Guid photoId,
        int longEdge,
        ClaimsPrincipal principal,
        LotStore lots,
        IPhotoStorage storage,
        ILogger<PhotoFileResult> logger,
        CancellationToken cancellationToken) =>
        await lots.HasOwnPhotoAsync(id, principal.GetUserId(), photoId, longEdge, cancellationToken)
            ? Open(storage, logger, photoId, longEdge, isPublic: false)
            : PhotoError.NotFound.ToProblem();

    private static async Task<IResult> ViewInReviewAsync(
        Guid id,
        Guid photoId,
        int longEdge,
        LotStore lots,
        IPhotoStorage storage,
        ILogger<PhotoFileResult> logger,
        CancellationToken cancellationToken) =>
        await lots.HasPhotoInReviewAsync(id, photoId, longEdge, cancellationToken)
            ? Open(storage, logger, photoId, longEdge, isPublic: false)
            : PhotoError.NotFound.ToProblem();

    private static IResult Open(IPhotoStorage storage, ILogger logger, Guid photoId, int longEdge, bool isPublic)
    {
        if (storage.OpenRead(photoId, longEdge) is { } content)
        {
            return new PhotoFileResult(content, isPublic);
        }

        logger.LogError("Photo {PhotoId} has no file for size {LongEdge}", photoId, longEdge);

        return PhotoError.NotFound.ToProblem();
    }

    private sealed record BodyLimit(long? MaxRequestBodySize) : IRequestSizeLimitMetadata;
}

internal sealed class PhotoFileResult(Stream content, bool isPublic) : IResult
{
    private const string PublicCache = "public, max-age=31536000, immutable";
    private const string PrivateCache = "private, no-store";

    public Task ExecuteAsync(HttpContext httpContext)
    {
        var headers = httpContext.Response.Headers;
        headers.CacheControl = isPublic ? PublicCache : PrivateCache;

        if (isPublic)
        {
            headers.AccessControlAllowOrigin = "*";
            headers["Cross-Origin-Resource-Policy"] = "cross-origin";
        }

        return TypedResults.Stream(content, "image/webp").ExecuteAsync(httpContext);
    }
}
