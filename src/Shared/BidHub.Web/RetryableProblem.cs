using System.Globalization;
using Microsoft.AspNetCore.Http;

namespace BidHub.Web;

public sealed class RetryableProblem(int statusCode, string code, string detail, TimeSpan retryAfter) : IResult
{
    public static RetryableProblem RateLimited(TimeSpan retryAfter) => new(
        StatusCodes.Status429TooManyRequests,
        "rate_limited",
        "Too many requests. Try again later.",
        retryAfter);

    public Task ExecuteAsync(HttpContext httpContext)
    {
        var seconds = Math.Max(1, (long)Math.Ceiling(retryAfter.TotalSeconds));
        httpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);

        return TypedResults
            .Problem(detail, statusCode: statusCode, extensions: new Dictionary<string, object?> { ["code"] = code })
            .ExecuteAsync(httpContext);
    }
}
