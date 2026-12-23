using BidHub.Identity.Application;
using Microsoft.AspNetCore.Http;

namespace BidHub.Identity.Endpoints;

internal static class DeviceCookie
{
    public const string Name = "bidhub_device";
    public const string Path = $"{RefreshTokenCookie.Path}/login";

    public static string? Read(HttpRequest request) => request.Cookies[Name];

    public static void Write(HttpResponse response, DeviceToken token) =>
        response.Cookies.Append(Name, token.Value, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = Path,
            Expires = token.ExpiresAt,
        });
}
