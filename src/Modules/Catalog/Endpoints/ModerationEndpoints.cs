using System.Security.Claims;
using BidHub.Catalog.Application;
using BidHub.Catalog.Infrastructure;
using BidHub.Web;
using BidHub.Web.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace BidHub.Catalog.Endpoints;

internal static class ModerationEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup("/moderation/lots").RequireAuthorization(AccessPolicies.Moderator);

        group.MapGet("/", ListAsync);
        group.MapGet("/{id:guid}", FindAsync);
        group.MapPost("/{id:guid}/approve", ApproveAsync);
        group.MapPost("/{id:guid}/return", ReturnAsync);
    }

    private static async Task<IResult> ListAsync(
        ReviewQueueQuery query,
        LotStore lots,
        CancellationToken cancellationToken) =>
        TypedResults.Ok((await lots.ListInReviewAsync(query, cancellationToken)).Select(LotUnderReview.From));

    private static async Task<IResult> FindAsync(
        Guid id,
        ModerationService moderation,
        CancellationToken cancellationToken) =>
        (await moderation.FindAsync(id, cancellationToken)).ToHttpResult();

    private static async Task<IResult> ApproveAsync(
        Guid id,
        ApproveLotRequest request,
        ClaimsPrincipal principal,
        ModerationService moderation,
        CancellationToken cancellationToken) =>
        (await moderation.ApproveAsync(id, principal.GetUserId(), request.Submission, cancellationToken)).ToHttpResult();

    private static async Task<IResult> ReturnAsync(
        Guid id,
        ReturnLotRequest request,
        ClaimsPrincipal principal,
        ModerationService moderation,
        CancellationToken cancellationToken) =>
        (await moderation.ReturnAsync(id, principal.GetUserId(), request.Submission, request.Reason, cancellationToken))
            .ToHttpResult();
}
