using Microsoft.AspNetCore.Http;

namespace BidHub.Identity.Application;

internal sealed record AuthError(int StatusCode, string Code, string Detail)
{
    public static readonly AuthError EmailTaken = new(
        StatusCodes.Status409Conflict, "email_taken", "An account with this email already exists.");

    public static readonly AuthError InvalidCredentials = new(
        StatusCodes.Status401Unauthorized, "invalid_credentials", "The email or password is incorrect.");

    public static readonly AuthError InvalidRefreshToken = new(
        StatusCodes.Status401Unauthorized, "invalid_refresh_token", "The session has ended. Sign in again.");

    public static readonly AuthError RefreshAlreadyRotated = new(
        StatusCodes.Status409Conflict,
        "refresh_already_rotated",
        "The session was just refreshed by another request. Retry once.");

    public static readonly AuthError OriginNotAllowed = new(
        StatusCodes.Status403Forbidden, "origin_not_allowed", "The request origin is not allowed.");

    public static readonly AuthError ServerBusy = new(
        StatusCodes.Status503ServiceUnavailable, "server_busy", "The server is busy. Try again in a moment.")
    {
        RetryAfter = TimeSpan.FromSeconds(1),
    };

    public TimeSpan? RetryAfter { get; private init; }
}

internal readonly record struct AuthResult<T>(T? Value, AuthError? Error)
    where T : class
{
    public static implicit operator AuthResult<T>(T value) => new(value, null);

    public static implicit operator AuthResult<T>(AuthError error) => new(null, error);
}
