using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace BidHub.Api;

internal static class OpenApiSchemas
{
    public static Task SimplifyAsync(
        OpenApiSchema schema,
        OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (schema is { Pattern: not null, Type: { } type } && type.HasFlag(JsonSchemaType.Integer))
        {
            schema.Type = type & ~JsonSchemaType.String;
            schema.Pattern = null;
        }

        if (context.JsonTypeInfo.Type == typeof(IReadOnlyDictionary<string, object>))
        {
            schema.AdditionalProperties = new OpenApiSchema
            {
                Type = JsonSchemaType.String | JsonSchemaType.Integer | JsonSchemaType.Boolean,
            };
        }

        return Task.CompletedTask;
    }
}
