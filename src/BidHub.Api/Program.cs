using BidHub.Api;
using BidHub.Api.Protection;
using BidHub.Identity;
using BidHub.Persistence;
using BidHub.Web;
using BidHub.Web.RateLimiting;
using BidHub.Web.Validation;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.AddPostgres();
builder.AddMongo();
builder.AddRedis(failureStatus: HealthStatus.Degraded);
builder.AddApiProtection();
builder.AddIdentityModule();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemCodes.AddDefaultCode);
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);

var app = builder.Build();

if (args is ["migrate"])
{
    await app.Services.MigrateIdentityAsync();
    return;
}

app.UseForwardedHeaders();
app.UseSecurityHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseClientIpRateLimits();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready");
app.MapApi().MapIdentityEndpoints();
app.EnsureRequestsHaveValidators();

// temporary comment
app.Run();
