using BidHub.Identity.Application;
using BidHub.Web.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace BidHub.Identity.Endpoints;

internal sealed class LoginRateLimiter(
    IRateLimiter limiter,
    DeviceTokens deviceTokens,
    IOptions<IdentityModuleOptions> options)
{
    public async Task<RateLimitDecision> AcquireAsync(HttpContext context, string email, Guid? deviceId)
    {
        var limits = options.Value.RateLimits;
        var account = deviceTokens.GetAccountPartition(email);

        if (deviceId is { } id)
        {
            return await limiter.AcquireAsync("login-device", limits.LoginPerDevice, $"{id:N}:{account}");
        }

        var decision = await limiter.AcquireAsync(
            "login-ip-account",
            limits.LoginPerClientIpAndAccount,
            $"{ClientIp.GetPartition(context)}:{account}");

        return decision.IsAllowed
            ? await limiter.AcquireAsync("login-account", limits.LoginPerAccount, account)
            : decision;
    }
}
