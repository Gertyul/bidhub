using Microsoft.AspNetCore.Http;

namespace BidHub.Web;

public sealed record ApiError(int StatusCode, string Code, string Detail)
{
    public TimeSpan? RetryAfter { get; init; }

    public IResult ToProblem() =>
        RetryAfter is { } retryAfter
            ? new RetryableProblem(StatusCode, Code, Detail, retryAfter)
            : TypedResults.Problem(
                Detail,
                statusCode: StatusCode,
                extensions: new Dictionary<string, object?> { ["code"] = Code });
}

public readonly record struct ApiResult<T>(T? Value, ApiError? Error)
    where T : class
{
    public static implicit operator ApiResult<T>(T value) => new(value, null);

    public static implicit operator ApiResult<T>(ApiError error) => new(null, error);
}
