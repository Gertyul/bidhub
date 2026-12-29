using BidHub.Catalog;
using BidHub.Messaging;
using BidHub.Persistence;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

builder.AddPostgres();
builder.AddMongo();
builder.AddRabbitMq();
builder.AddCatalogDecisionDelivery();

var app = builder.Build();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false });
app.MapHealthChecks("/health/ready");

app.Run();
