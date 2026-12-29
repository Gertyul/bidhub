using System.Security.Claims;
using BidHub.Catalog.Application;
using BidHub.Catalog.Infrastructure;
using BidHub.Web;
using BidHub.Web.Authorization;
using BidHub.Web.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BidHub.Catalog.Endpoints;

internal static class LotEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        routes.MapGet("/categories", () => TypedResults.Ok(CategoryResponse.All))
            .WithName("listCategories");

        var lots = routes.MapGroup("/lots");
        lots.MapGet("/", SearchAsync)
            .LimitByClientIp("lot-search", services => GetLimits(services).SearchPerClientIp)
            .WithName("searchLots")
            .Produces<LotCatalogue>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .AddOpenApiOperationTransformer(LotSearchDescription.DescribeAsync);
        lots.MapGet("/{id:guid}", FindPublicAsync)
            .WithName("findLot")
            .Produces<PublicLotDetails>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        var own = routes.MapGroup("/lots").RequireAuthorization(AccessPolicies.Seller);
        own.MapGet("/mine", ListOwnAsync);
        own.MapGet("/mine/{id:guid}", FindOwnAsync);
        own.MapPost("/", CreateAsync);
        own.MapPut("/{id:guid}", UpdateAsync);
        own.MapDelete("/{id:guid}", DeleteAsync);
        own.MapPost("/{id:guid}/submit", SubmitAsync);
    }

    private static CatalogRateLimits GetLimits(IServiceProvider services) =>
        services.GetRequiredService<IOptions<CatalogModuleOptions>>().Value.RateLimits;

    private static async Task<IResult> SearchAsync(
        LotSearchQuery query,
        LotStore lots,
        IOptions<CatalogModuleOptions> options,
        TimeProvider timeProvider,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var page = lots.SearchAsync(query, now, cancellationToken);
        var counts = lots.CountByCategoryAsync(query, now, cancellationToken);
        await Task.WhenAll(page, counts);

        return TypedResults.Ok(LotCatalogue.From(
            await page, await counts, query.Category, options.Value.Photos.PublicBaseUrl));
    }

    private static async Task<IResult> FindPublicAsync(
        Guid id,
        LotStore lots,
        IOptions<CatalogModuleOptions> options,
        CancellationToken cancellationToken) =>
        await lots.FindPublicAsync(id, cancellationToken) is { } lot
            ? TypedResults.Ok(PublicLotDetails.From(lot, options.Value.Photos.PublicBaseUrl))
            : CatalogError.LotNotFound.ToProblem();

    private static async Task<IResult> ListOwnAsync(
        OwnLotsQuery query,
        ClaimsPrincipal principal,
        LotStore lots,
        CancellationToken cancellationToken) =>
        TypedResults.Ok((await lots.ListOwnAsync(principal.GetUserId(), query, cancellationToken)).Select(OwnLot.From));

    private static async Task<IResult> FindOwnAsync(
        Guid id,
        ClaimsPrincipal principal,
        LotService lots,
        CancellationToken cancellationToken) =>
        (await lots.FindOwnAsync(id, principal.GetUserId(), cancellationToken)).ToHttpResult();

    private static async Task<IResult> CreateAsync(
        CreateLotRequest request,
        HttpContext context,
        LotService lots,
        IRateLimiter limiter,
        CancellationToken cancellationToken)
    {
        var sellerId = context.User.GetUserId();
        var decision = await limiter.AcquireAsync(
            "lot-creation",
            GetLimits(context.RequestServices).LotCreationPerSeller,
            sellerId.ToString("N"));

        if (!decision.IsAllowed)
        {
            return RetryableProblem.RateLimited(decision.RetryAfter);
        }

        var lot = await lots.CreateAsync(sellerId, request, cancellationToken);

        return TypedResults.Created($"{ApiRoutes.Prefix}/lots/mine/{lot.Id}", lot);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateLotRequest request,
        ClaimsPrincipal principal,
        LotService lots,
        CancellationToken cancellationToken) =>
        (await lots.UpdateAsync(id, principal.GetUserId(), request, cancellationToken)).ToHttpResult();

    private static async Task<IResult> SubmitAsync(
        Guid id,
        SubmitLotRequest request,
        ClaimsPrincipal principal,
        LotService lots,
        CancellationToken cancellationToken) =>
        (await lots.SubmitAsync(id, principal.GetUserId(), request.Version, cancellationToken)).ToHttpResult();

    private static async Task<IResult> DeleteAsync(
        Guid id,
        long version,
        ClaimsPrincipal principal,
        LotService lots,
        CancellationToken cancellationToken) =>
        await lots.DeleteAsync(id, principal.GetUserId(), version, cancellationToken) is { } error
            ? error.ToProblem()
            : TypedResults.NoContent();
}
