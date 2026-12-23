using System.Security.Claims;
using BidHub.Identity.Application;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.IdentityModel.JsonWebTokens;

namespace BidHub.Identity.Endpoints;

internal sealed record AccessTokenResponse(string AccessToken, DateTimeOffset ExpiresAt);

internal static class AuthEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup(RefreshTokenCookie.Path);

        group.MapPost("/register", RegisterAsync).AddEndpointFilter<ValidationFilter<RegisterRequest>>();
        group.MapPost("/login", LoginAsync).AddEndpointFilter<ValidationFilter<LoginRequest>>();
        group.MapPost("/refresh", RefreshAsync).AddEndpointFilter<OriginFilter>();
        group.MapPost("/logout", LogoutAsync).AddEndpointFilter<OriginFilter>();
        group.MapGet("/me", GetCurrentUserAsync).RequireAuthorization();
    }

    private static async Task<IResult> RegisterAsync(
        RegisterRequest request,
        AccountService accounts,
        CancellationToken cancellationToken)
    {
        var (profile, error) = await accounts.RegisterAsync(request, cancellationToken);

        return error is null
            ? TypedResults.Created($"{RefreshTokenCookie.Path}/me", profile)
            : error.ToProblem();
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        SessionService sessions,
        HttpResponse response,
        CancellationToken cancellationToken) =>
        ToResult(await sessions.LoginAsync(request, cancellationToken), response);

    private static async Task<IResult> RefreshAsync(
        HttpContext context,
        SessionService sessions,
        CancellationToken cancellationToken) =>
        RefreshTokenCookie.Read(context.Request) is { } secret
            ? ToResult(await sessions.RefreshAsync(secret, cancellationToken), context.Response)
            : AuthError.InvalidRefreshToken.ToProblem();

    private static async Task<IResult> LogoutAsync(
        HttpContext context,
        SessionService sessions,
        CancellationToken cancellationToken)
    {
        if (RefreshTokenCookie.Read(context.Request) is { } secret)
        {
            await sessions.LogoutAsync(secret, cancellationToken);
        }

        RefreshTokenCookie.Delete(context.Response);

        return TypedResults.NoContent();
    }

    private static async Task<IResult> GetCurrentUserAsync(
        ClaimsPrincipal principal,
        AccountService accounts,
        CancellationToken cancellationToken) =>
        Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId)
        && await accounts.FindProfileAsync(userId, cancellationToken) is { } profile
            ? TypedResults.Ok(profile)
            : TypedResults.Unauthorized();

    private static IResult ToResult(AuthResult<SessionTokens> result, HttpResponse response)
    {
        if (result.Value is not { } tokens)
        {
            return result.Error!.ToProblem();
        }

        RefreshTokenCookie.Write(response, tokens.RefreshToken, tokens.RefreshTokenExpiresAt);
        response.Headers.CacheControl = "no-store";

        return TypedResults.Ok(new AccessTokenResponse(tokens.AccessToken.Value, tokens.AccessToken.ExpiresAt));
    }
}
