using System.Text.Json;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;

namespace BidHub.Web;

public sealed record ApiError(int StatusCode, string Code, string Detail)
{
    public TimeSpan? RetryAfter { get; init; }

    public IDictionary<string, string[]>? Errors { get; private init; }

    public static ApiError Validation(IEnumerable<ValidationFailure> failures) =>
        new(StatusCodes.Status400BadRequest, "validation_failed", "One or more fields are invalid.")
        {
            Errors = failures
                .GroupBy(failure => ToJsonPath(failure.PropertyName))
                .ToDictionary(group => group.Key, group => group.Select(failure => failure.ErrorMessage).ToArray()),
        };

    public IResult ToProblem()
    {
        if (RetryAfter is { } retryAfter)
        {
            return new RetryableProblem(StatusCode, Code, Detail, retryAfter);
        }

        var extensions = new Dictionary<string, object?> { ["code"] = Code };

        return Errors is null
            ? TypedResults.Problem(Detail, statusCode: StatusCode, extensions: extensions)
            : TypedResults.ValidationProblem(Errors, extensions: extensions);
    }

    private static string ToJsonPath(string propertyPath) =>
        string.Join('.', propertyPath.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));
}

public readonly record struct ApiResult<T>(T? Value, ApiError? Error)
    where T : class
{
    public IResult ToHttpResult() => Error is null ? TypedResults.Ok(Value) : Error.ToProblem();

    public static implicit operator ApiResult<T>(T value) => new(value, null);

    public static implicit operator ApiResult<T>(ApiError error) => new(null, error);
}
