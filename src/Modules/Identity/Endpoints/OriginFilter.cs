using BidHub.Identity.Application;
using BidHub.Web.Origins;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace BidHub.Identity.Endpoints;

internal sealed class OriginFilter(IOptions<AllowedOriginsOptions> options) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var origin = context.HttpContext.Request.Headers.Origin;
        var isAllowed = origin.Count == 1
            && options.Value.AllowedOrigins.Contains(origin[0], StringComparer.Ordinal);

        return isAllowed ? await next(context) : AuthError.OriginNotAllowed.ToProblem();
    }
}
