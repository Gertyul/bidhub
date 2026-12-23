using Microsoft.Net.Http.Headers;

namespace BidHub.IntegrationTests.Protection;

internal static class DeviceCookieReader
{
    public static SetCookieHeaderValue ReadDeviceCookie(this HttpResponseMessage response) =>
        SetCookieHeaderValue
            .ParseList([.. response.Headers.GetValues(HeaderNames.SetCookie)])
            .Single(cookie => cookie.Name == "bidhub_device");

    public static string ReadDeviceToken(this HttpResponseMessage response) =>
        response.ReadDeviceCookie().Value.ToString();
}
