using System.Text.Json.Nodes;
using BidHub.Catalog.Application;
using BidHub.Catalog.Domain;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace BidHub.Catalog.Endpoints;

internal static class LotSearchDescription
{
    public static Task DescribeAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        operation.Parameters =
        [
            Query("page", Number(1, Paging.MaximumPage)),
            Query("pageSize", Number(1, Paging.MaximumPageSize)),
            Query("sort", Choice(Enum.GetNames<LotSort>())),
            Query("search", new OpenApiSchema { Type = JsonSchemaType.String }),
            Query("category", Choice(Categories.All.Select(category => category.Key))),
            Query("minPriceCents", Number(0, LotTerms.MaximumPriceCents)),
            Query("maxPriceCents", Number(0, LotTerms.MaximumPriceCents)),
            Query("startsFrom", Time()),
            Query("startsTo", Time()),
        ];

        return Task.CompletedTask;
    }

    private static OpenApiParameter Query(string name, OpenApiSchema schema) =>
        new() { Name = name, In = ParameterLocation.Query, Schema = schema };

    private static OpenApiSchema Number(long minimum, long maximum) => new()
    {
        Type = JsonSchemaType.Integer,
        Format = "int64",
        Minimum = minimum.ToString(System.Globalization.CultureInfo.InvariantCulture),
        Maximum = maximum.ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    private static OpenApiSchema Choice(IEnumerable<string> values) => new()
    {
        Type = JsonSchemaType.String,
        Enum = [.. values.Select(value => (JsonNode)value)],
    };

    private static OpenApiSchema Time() => new() { Type = JsonSchemaType.String, Format = "date-time" };
}
