using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace BidHub.IntegrationTests.Identity;

internal static class AuthRequests
{
    public const string AllowedOrigin = "http://localhost:5173";
    private const string RefreshCookie = "bidhub_refresh";

    public static Task<HttpResponseMessage> LoginAsync(
        this HttpClient client,
        string email,
        string password = IdentityApi.Password) =>
        client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password },
            TestContext.Current.CancellationToken);

    public static async Task<string> LoginForRefreshTokenAsync(this HttpClient client, string email)
    {
        using var response = await client.LoginAsync(email);
        response.EnsureSuccessStatusCode();

        return response.ReadRefreshToken();
    }

    public static async Task<string> LoginForAccessTokenAsync(this HttpClient client, string email)
    {
        using var response = await client.LoginAsync(email);
        response.EnsureSuccessStatusCode();

        return await response.ReadAccessTokenAsync();
    }

    public static Task<HttpResponseMessage> RefreshAsync(
        this HttpClient client,
        string? refreshToken,
        string? origin = AllowedOrigin) =>
        client.PostWithCookieAsync("/api/auth/refresh", refreshToken, origin);

    public static Task<HttpResponseMessage> LogoutAsync(
        this HttpClient client,
        string? refreshToken,
        string? origin = AllowedOrigin) =>
        client.PostWithCookieAsync("/api/auth/logout", refreshToken, origin);

    public static Task<HttpResponseMessage> GetWithTokenAsync(
        this HttpClient client,
        string path,
        string? accessToken) =>
        client.SendWithTokenAsync(HttpMethod.Get, path, accessToken);

    public static async Task<HttpResponseMessage> SendWithTokenAsync(
        this HttpClient client,
        HttpMethod method,
        string path,
        string? accessToken,
        object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Content = body is null ? null : JsonContent.Create(body);
        request.Headers.Authorization = accessToken is null
            ? null
            : new AuthenticationHeaderValue("Bearer", accessToken);

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    public static SetCookieHeaderValue ReadRefreshCookie(this HttpResponseMessage response) =>
        SetCookieHeaderValue
            .ParseList([.. response.Headers.GetValues(HeaderNames.SetCookie)])
            .Single(cookie => cookie.Name == RefreshCookie);

    public static string ReadRefreshToken(this HttpResponseMessage response) =>
        response.ReadRefreshCookie().Value.ToString();

    public static async Task<string> ReadAccessTokenAsync(this HttpResponseMessage response) =>
        (await response.ReadJsonAsync()).GetProperty("accessToken").GetString()!;

    public static Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response) =>
        response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

    public static async Task<JsonElement> AssertProblemAsync(
        this HttpResponseMessage response,
        System.Net.HttpStatusCode statusCode,
        string code)
    {
        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.ReadJsonAsync();
        Assert.Equal((int)statusCode, problem.GetProperty("status").GetInt32());
        Assert.Equal(code, problem.GetProperty("code").GetString());

        return problem;
    }

    private static async Task<HttpResponseMessage> PostWithCookieAsync(
        this HttpClient client,
        string path,
        string? refreshToken,
        string? origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);

        if (refreshToken is not null)
        {
            request.Headers.Add(HeaderNames.Cookie, $"{RefreshCookie}={refreshToken}");
        }

        if (origin is not null)
        {
            request.Headers.Add(HeaderNames.Origin, origin);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
