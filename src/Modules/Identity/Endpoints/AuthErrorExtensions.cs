using BidHub.Identity.Application;
using BidHub.Web;
using Microsoft.AspNetCore.Http;

namespace BidHub.Identity.Endpoints;

internal static class AuthErrorExtensions
{
    public static IResult ToProblem(this AuthError error) =>
        error.RetryAfter is { } retryAfter
            ? new RetryableProblem(error.StatusCode, error.Code, error.Detail, retryAfter)
            : TypedResults.Problem(
                error.Detail,
                statusCode: error.StatusCode,
                extensions: new Dictionary<string, object?> { ["code"] = error.Code });
}
