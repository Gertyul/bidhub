using System.Text;
using BidHub.Identity.Application;
using BidHub.Identity.Domain;
using BidHub.Identity.Endpoints;
using BidHub.Identity.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace BidHub.Identity;

public static class IdentityModule
{
    public static IHostApplicationBuilder AddIdentityModule(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;

        services.AddOptions<IdentityModuleOptions>()
            .BindConfiguration(IdentityModuleOptions.SectionName)
            .Validate(
                options => Encoding.UTF8.GetByteCount(options.SigningKey) >= IdentityModuleOptions.MinimumSigningKeyBytes,
                $"Identity:SigningKey must be set and contain at least {IdentityModuleOptions.MinimumSigningKeyBytes} bytes.")
            .Validate(
                options => options.RefreshReuseWindow >= TimeSpan.Zero,
                "Identity:RefreshReuseWindow must not be negative.")
            .ValidateOnStart();

        services.AddDbContext<IdentityDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>(), npgsql =>
                npgsql.MigrationsHistoryTable(IdentityDbContext.MigrationsHistoryTable, IdentityDbContext.Schema)));

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<IAccessTokenIssuer, AccessTokenIssuer>();
        services.AddScoped<AccountService>();
        services.AddScoped<SessionService>();
        services.AddScoped<DemoAccountSeeder>();

        ValidatorOptions.Global.LanguageManager.Enabled = false;
        services.AddSingleton<IValidator<RegisterRequest>, RegisterRequestValidator>();
        services.AddSingleton<IValidator<LoginRequest>, LoginRequestValidator>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.ConfigureOptions<ConfigureJwtBearer>();
        services.AddAuthorizationBuilder()
            .AddPolicy(IdentityPolicies.Moderator, policy => policy.RequireRole(Role.Moderator))
            .AddPolicy(IdentityPolicies.Manager, policy => policy.RequireRole(Role.Manager));

        return builder;
    }

    public static IEndpointRouteBuilder MapIdentityEndpoints(this IEndpointRouteBuilder routes)
    {
        AuthEndpoints.Map(routes);

        return routes;
    }

    public static async Task MigrateIdentityAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Database.MigrateAsync(cancellationToken);

        if (scope.ServiceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            await scope.ServiceProvider.GetRequiredService<DemoAccountSeeder>().SeedAsync(cancellationToken);
        }
    }
}
