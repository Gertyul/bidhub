using BidHub.Web.Validation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace BidHub.Web;

public static class ApiRoutes
{
    public const string Prefix = "/api";

    public static RouteGroupBuilder MapApi(this IEndpointRouteBuilder routes) =>
        routes.MapGroup(Prefix).AddEndpointFilterFactory(RequestValidation.CreateFilter);
}
