using System.Security.Claims;

namespace BidHub.Web.Authorization;

public static class CurrentUser
{
    private const string SubjectClaim = "sub";

    public static Guid? FindUserId(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(SubjectClaim), out var userId) ? userId : null;

    public static Guid GetUserId(this ClaimsPrincipal principal) =>
        principal.FindUserId() ?? throw new InvalidOperationException("The access token has no valid user id.");
}
