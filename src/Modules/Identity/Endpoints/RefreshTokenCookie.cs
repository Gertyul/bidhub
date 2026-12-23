using BidHub.Web;
using Microsoft.AspNetCore.Http;

namespace BidHub.Identity.Endpoints;

internal static class RefreshTokenCookie
{
    public const string Name = "bidhub_refresh";
    public const string Path = $"{ApiRoutes.Prefix}{AuthEndpoints.Prefix}";

    public static string? Read(HttpRequest request) =>
        request.Cookies.TryGetValue(Name, out var value) && !string.IsNullOrEmpty(value) ? value : null;

    public static void Write(HttpResponse response, string value, DateTimeOffset expiresAt)
    {
        var options = CreateOptions();
        options.Expires = expiresAt;
        response.Cookies.Append(Name, value, options);
    }

    public static void Delete(HttpResponse response) => response.Cookies.Delete(Name, CreateOptions());

    private static CookieOptions CreateOptions() => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = Path,
    };
}
