using System.Security.Claims;
using BidHub.Identity.Application;
using BidHub.Web;
using BidHub.Web.Authorization;
using BidHub.Web.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace BidHub.Identity.Endpoints;

internal sealed record AccessTokenResponse(string AccessToken, DateTimeOffset ExpiresAt);

internal static class AuthEndpoints
{
    public const string Prefix = "/auth";

    public static void Map(IEndpointRouteBuilder routes)
    {
        var group = routes.MapGroup(Prefix);

        group.MapPost("/register", RegisterAsync)
            .LimitByClientIp("registration", services => GetLimits(services).RegistrationPerClientIp);
        group.MapPost("/login", LoginAsync)
            .LimitByClientIp("login-ip", services => GetLimits(services).LoginPerClientIp);
        group.MapPost("/refresh", RefreshAsync).AddEndpointFilter<OriginFilter>();
        group.MapPost("/logout", LogoutAsync).AddEndpointFilter<OriginFilter>();
        group.MapGet("/me", GetCurrentUserAsync).RequireAuthorization();
        group.MapPut("/me/roles/seller", EnableSellerAsync).RequireAuthorization();
    }

    private static IdentityRateLimits GetLimits(IServiceProvider services) =>
        services.GetRequiredService<IOptions<IdentityModuleOptions>>().Value.RateLimits;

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
        HttpContext context,
        SessionService sessions,
        LoginRateLimiter limiter,
        DeviceTokens deviceTokens,
        CancellationToken cancellationToken)
    {
        var deviceId = deviceTokens.FindDeviceId(DeviceCookie.Read(context.Request), request.Email);
        var decision = await limiter.AcquireAsync(context, request.Email, deviceId);

        if (!decision.IsAllowed)
        {
            return RetryableProblem.RateLimited(decision.RetryAfter);
        }

        var result = await sessions.LoginAsync(request, cancellationToken);

        if (result.Error is null)
        {
            DeviceCookie.Write(context.Response, deviceTokens.Issue(request.Email, deviceId ?? Guid.NewGuid()));
        }

        return ToResult(result, context.Response);
    }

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
        principal.FindUserId() is { } userId
        && await accounts.FindProfileAsync(userId, cancellationToken) is { } profile
            ? TypedResults.Ok(profile)
            : TypedResults.Unauthorized();

    private static async Task<IResult> EnableSellerAsync(
        ClaimsPrincipal principal,
        AccountService accounts,
        CancellationToken cancellationToken) =>
        principal.FindUserId() is { } userId
        && await accounts.EnableSellerAsync(userId, cancellationToken) is { } profile
            ? TypedResults.Ok(profile)
            : TypedResults.Unauthorized();

    private static IResult ToResult(ApiResult<SessionTokens> result, HttpResponse response)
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
