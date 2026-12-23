using System.Net;
using System.Net.Http.Json;
using BidHub.IntegrationTests.Identity;
using BidHub.Web;
using BidHub.Web.Validation;
using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BidHub.IntegrationTests.Protection;

public sealed class RequestValidationTests
{
    [Fact]
    public async Task Endpoint_without_a_validator_prevents_startup()
    {
        await using var app = CreateApp(services => { });

        var exception = Assert.Throws<InvalidOperationException>(app.EnsureRequestsHaveValidators);

        Assert.Contains(nameof(LotRequest), exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"title":"","seller":{"city":"Kyiv"}}""", "validation_failed", "title")]
    [InlineData("""{"title":"Watch","seller":{"city":""}}""", "validation_failed", "seller.city")]
    [InlineData("""{"title":"Watch","seller":{"city":"Kyiv"},"price":1}""", "bad_request", null)]
    public async Task Any_module_gets_the_same_validation(string json, string code, string? field)
    {
        await using var app = CreateApp(services => services.AddSingleton<IValidator<LotRequest>, LotRequestValidator>());
        app.EnsureRequestsHaveValidators();
        await app.StartAsync(TestContext.Current.CancellationToken);
        using var client = app.GetTestClient();
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        using var response = await client.PostAsync("/api/lots", content, TestContext.Current.CancellationToken);

        if (field is null)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            return;
        }

        var problem = await response.AssertProblemAsync(HttpStatusCode.BadRequest, code);
        Assert.Equal([field], problem.GetProperty("errors").EnumerateObject().Select(error => error.Name));
    }

    private static WebApplication CreateApp(Action<IServiceCollection> configureServices)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddProblemDetails();
        builder.Services.AddRequestValidation();
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
        configureServices(builder.Services);
        var app = builder.Build();
        app.MapApi().MapPost("/lots", (LotRequest request) => TypedResults.Ok(request));

        return app;
    }

    private sealed record Seller(string City);

    private sealed record LotRequest(string Title, Seller Seller);

    private sealed class LotRequestValidator : AbstractValidator<LotRequest>
    {
        public LotRequestValidator()
        {
            RuleFor(x => x.Title).NotEmpty();
            RuleFor(x => x.Seller.City).NotEmpty();
        }
    }
}
