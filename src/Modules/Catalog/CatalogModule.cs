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

        AddStores(services);
        services.AddSingleton<PhotoProcessor>();
        services.AddSingleton<PhotoGate>();
        services.AddSingleton<PhotoRemoval>();
        services.AddSingleton<PhotoService>();
        services.AddSingleton<LotService>();
        services.AddScoped<ModerationService>();
        services.AddScoped<DemoLotSeeder>();

        services.AddSingleton<IValidator<CreateLotRequest>, CreateLotRequestValidator>();
        services.AddSingleton<IValidator<UpdateLotRequest>, UpdateLotRequestValidator>();
        services.AddSingleton<IValidator<SubmitLotRequest>, SubmitLotRequestValidator>();
        services.AddSingleton<IValidator<OrderPhotosRequest>, OrderPhotosRequestValidator>();
        services.AddSingleton<IValidator<ApproveLotRequest>, ApproveLotRequestValidator>();
        services.AddSingleton<IValidator<ReturnLotRequest>, ReturnLotRequestValidator>();
        services.AddSingleton<IValidator<LotSearchQuery>, ParsedQueryValidator<LotSearchQuery>>();
        services.AddSingleton<IValidator<OwnLotsQuery>, ParsedQueryValidator<OwnLotsQuery>>();
        services.AddSingleton<IValidator<ReviewQueueQuery>, ParsedQueryValidator<ReviewQueueQuery>>();

        return builder;
    }

    public static IHostApplicationBuilder AddCatalogBackgroundWork(this IHostApplicationBuilder builder)
    {
        AddStores(builder.Services);
        builder.Services.AddSingleton<PhotoCleanup>();
        builder.Services.AddHostedService<DecisionDeliveryWorker>();
        builder.Services.AddHostedService<PhotoCleanupWorker>();

        return builder;
    }

    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder routes)
    {
        LotEndpoints.Map(routes);
        PhotoEndpoints.Map(routes);
        ModerationEndpoints.Map(routes);

        return routes;
    }

    public static async Task MigrateCatalogAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<CatalogDbContext>().Database.MigrateAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<LotCollection>().CreateIndexesAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<PhotoFileStore>().CreateIndexesAsync(cancellationToken);

        while (await scope.ServiceProvider.GetRequiredService<DecisionDelivery>().DeliverNextAsync(cancellationToken))
        {
        }
    }

    public static async Task SeedDemoLotsAsync(
        this IServiceProvider services,
        Guid sellerId,
        Guid moderatorId,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DemoLotSeeder>()
            .SeedAsync(sellerId, moderatorId, cancellationToken);
    }

    private static void AddStores(IServiceCollection services)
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
        services.AddSingleton<PhotoFileStore>();
        services.AddSingleton<PhotoDirectory>();
        services.AddSingleton<IPhotoStorage, LocalPhotoStorage>();
        services.AddSingleton<IncomingPhotos>();
        services.AddScoped<DecisionDelivery>();
    }
}
