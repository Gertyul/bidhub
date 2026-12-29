using BidHub.Catalog.Application;
using BidHub.Catalog.Endpoints;
using BidHub.Catalog.Infrastructure;
using FluentValidation;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace BidHub.Catalog;

public static class CatalogModule
{
    public static IHostApplicationBuilder AddCatalogModule(this IHostApplicationBuilder builder)
    {
        var services = builder.Services;

        AddDecisions(services);
        services.AddSingleton<LotService>();
        services.AddScoped<ModerationService>();

        services.AddSingleton<IValidator<CreateLotRequest>, CreateLotRequestValidator>();
        services.AddSingleton<IValidator<UpdateLotRequest>, UpdateLotRequestValidator>();
        services.AddSingleton<IValidator<SubmitLotRequest>, SubmitLotRequestValidator>();
        services.AddSingleton<IValidator<ApproveLotRequest>, ApproveLotRequestValidator>();
        services.AddSingleton<IValidator<ReturnLotRequest>, ReturnLotRequestValidator>();
        services.AddSingleton<IValidator<LotSearchQuery>, ParsedQueryValidator<LotSearchQuery>>();
        services.AddSingleton<IValidator<OwnLotsQuery>, ParsedQueryValidator<OwnLotsQuery>>();
        services.AddSingleton<IValidator<ReviewQueueQuery>, ParsedQueryValidator<ReviewQueueQuery>>();

        return builder;
    }

    public static IHostApplicationBuilder AddCatalogDecisionDelivery(this IHostApplicationBuilder builder)
    {
        AddDecisions(builder.Services);
        builder.Services.AddHostedService<DecisionDeliveryWorker>();

        return builder;
    }

    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder routes)
    {
        LotEndpoints.Map(routes);
        ModerationEndpoints.Map(routes);

        return routes;
    }

    public static async Task MigrateCatalogAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<LotCollection>().CreateIndexesAsync(cancellationToken);
    }

    private static void AddDecisions(IServiceCollection services)
    {
        services.AddSingleton<IValidateOptions<CatalogModuleOptions>, CatalogModuleOptionsValidator>();
        services.AddOptions<CatalogModuleOptions>()
            .BindConfiguration(CatalogModuleOptions.SectionName)
            .ValidateOnStart();

        services.AddDbContext<CatalogDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>(), npgsql =>
                npgsql.MigrationsHistoryTable(CatalogDbContext.MigrationsHistoryTable, CatalogDbContext.Schema)));

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<LotCollection>();
        services.AddSingleton<LotStore>();
        services.AddScoped<DecisionDelivery>();
    }
}
