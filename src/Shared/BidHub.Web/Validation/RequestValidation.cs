using System.Net.Mime;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace BidHub.Web.Validation;

public static class RequestValidation
{
    public static IServiceCollection AddRequestValidation(this IServiceCollection services)
    {
        ValidatorOptions.Global.LanguageManager.Enabled = false;

        return services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
    }

    public static void EnsureRequestsHaveValidators(this IEndpointRouteBuilder routes)
    {
        var services = routes.ServiceProvider.GetRequiredService<IServiceProviderIsService>();
        var missing = routes.DataSources
            .SelectMany(source => source.Endpoints)
            .SelectMany(endpoint => endpoint.Metadata
                .GetOrderedMetadata<IAcceptsMetadata>()
                .Where(accepts => accepts.ContentTypes.Contains(MediaTypeNames.Application.Json))
                .Select(accepts => accepts.RequestType)
                .OfType<Type>()
                .Where(type => !services.IsService(GetValidatorType(type)))
                .Select(type => $"{endpoint.DisplayName} ({type.Name})"))
            .ToArray();

        if (missing.Length > 0)
        {
            throw new InvalidOperationException(
                $"Endpoints accept a request body without a registered validator: {string.Join(", ", missing)}.");
        }
    }

    internal static EndpointFilterDelegate CreateFilter(
        EndpointFilterFactoryContext factory,
        EndpointFilterDelegate next)
    {
        var services = factory.ApplicationServices.GetRequiredService<IServiceProviderIsService>();
        var targets = factory.MethodInfo.GetParameters()
            .Select((parameter, index) => (Index: index, ValidatorType: GetValidatorType(parameter.ParameterType)))
            .Where(target => services.IsService(target.ValidatorType))
            .ToArray();

        return targets.Length == 0
            ? next
            : async context =>
            {
                foreach (var (index, validatorType) in targets)
                {
                    if (context.Arguments[index] is not { } argument)
                    {
                        continue;
                    }

                    var validator = (IValidator)context.HttpContext.RequestServices.GetRequiredService(validatorType);
                    var result = await validator.ValidateAsync(
                        new ValidationContext<object>(argument),
                        context.HttpContext.RequestAborted);

                    if (!result.IsValid)
                    {
                        return ApiError.Validation(result.Errors).ToProblem();
                    }
                }

                return await next(context);
            };
    }

    private static Type GetValidatorType(Type requestType) => typeof(IValidator<>).MakeGenericType(requestType);
}
