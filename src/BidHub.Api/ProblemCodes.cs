namespace BidHub.Api;

internal static class ProblemCodes
{
    public static void AddDefaultCode(ProblemDetailsContext context) =>
        context.ProblemDetails.Extensions.TryAdd("code", GetDefaultCode(context.ProblemDetails.Status));

    private static string GetDefaultCode(int? status) => status switch
    {
        StatusCodes.Status400BadRequest => "bad_request",
        StatusCodes.Status401Unauthorized => "unauthorized",
        StatusCodes.Status403Forbidden => "forbidden",
        StatusCodes.Status404NotFound => "not_found",
        StatusCodes.Status405MethodNotAllowed => "method_not_allowed",
        StatusCodes.Status413PayloadTooLarge => "payload_too_large",
        StatusCodes.Status415UnsupportedMediaType => "unsupported_media_type",
        StatusCodes.Status429TooManyRequests => "rate_limited",
        >= 500 => "internal_error",
        _ => "request_failed",
    };
}
