using BidHub.Identity.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace BidHub.Identity.Endpoints;

internal static class AuthErrorExtensions
{
    public static ProblemHttpResult ToProblem(this AuthError error) =>
        TypedResults.Problem(
            error.Detail,
            statusCode: error.StatusCode,
            extensions: new Dictionary<string, object?> { ["code"] = error.Code });
}
