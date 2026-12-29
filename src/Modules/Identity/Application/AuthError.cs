using BidHub.Web;
using Microsoft.AspNetCore.Http;

namespace BidHub.Identity.Application;

internal static class AuthError
{
    public static readonly ApiError EmailTaken = new(
        StatusCodes.Status409Conflict, "email_taken", "An account with this email already exists.");

    public static readonly ApiError InvalidCredentials = new(
        StatusCodes.Status401Unauthorized, "invalid_credentials", "The email or password is incorrect.");

    public static readonly ApiError InvalidRefreshToken = new(
        StatusCodes.Status401Unauthorized, "invalid_refresh_token", "The session has ended. Sign in again.");

    public static readonly ApiError RefreshAlreadyRotated = new(
        StatusCodes.Status409Conflict,
        "refresh_already_rotated",
        "The session was just refreshed by another request. Retry once.");

    public static readonly ApiError OriginNotAllowed = new(
        StatusCodes.Status403Forbidden, "origin_not_allowed", "The request origin is not allowed.");

    public static readonly ApiError ServerBusy = new(
        StatusCodes.Status503ServiceUnavailable, "server_busy", "The server is busy. Try again in a moment.")
    {
        RetryAfter = TimeSpan.FromSeconds(1),
    };
}
