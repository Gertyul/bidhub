using System.Text.Json;
using BidHub.Catalog.Domain;
using MongoDB.Bson;

namespace BidHub.Catalog.Application;

internal static class LotAttributes
{
    public static IEnumerable<(string Key, string Message)> Validate(
        Category category,
        Dictionary<string, JsonElement>? attributes)
    {
        foreach (var (key, value) in attributes ?? [])
        {
            if (category.FindAttribute(key) is not { } definition)
            {
                yield return (key, $"The category '{category.Name}' has no such attribute.");
            }
            else if (!IsEmpty(value) && Read(definition, value) is null)
            {
                yield return (key, Describe(definition));
            }
        }
    }

    public static BsonDocument ToDocument(Category category, Dictionary<string, JsonElement>? attributes)
    {
        var document = new BsonDocument();

        foreach (var definition in category.Attributes)
        {
            if (attributes is not null
                && attributes.TryGetValue(definition.Key, out var value)
                && !IsEmpty(value))
            {
                document.Add(
                    definition.Key,
                    Read(definition, value)
                        ?? throw new InvalidOperationException($"Attribute '{definition.Key}' was not validated."));
            }
        }

        return document;
    }

    public static IEnumerable<AttributeDefinition> FindMissing(Category category, BsonDocument attributes) =>
        category.Attributes.Where(attribute => attribute.IsRequired && !attributes.Contains(attribute.Key));

    public static IReadOnlyDictionary<string, object> ToResponse(BsonDocument attributes) =>
        attributes.ToDictionary(element => element.Name, element => BsonTypeMapper.MapToDotNetValue(element.Value));

    public static string Describe(AttributeDefinition definition) => definition.Type switch
    {
        AttributeType.Text =>
            $"'{definition.Name}' must be text of at most {AttributeDefinition.MaximumTextLength} characters on one line.",
        AttributeType.Number =>
            $"'{definition.Name}' must be a whole number from {definition.Minimum} to {definition.Maximum}.",
        AttributeType.Choice => $"'{definition.Name}' must be one of: {string.Join(", ", definition.Options)}.",
        AttributeType.Boolean => $"'{definition.Name}' must be true or false.",
        _ => throw new ArgumentOutOfRangeException(nameof(definition), definition.Type, null),
    };

    public static BsonValue? ReadText(AttributeDefinition definition, string text)
    {
        var trimmed = text.Trim();

        return definition.Type switch
        {
            AttributeType.Text when trimmed.Length is > 0 and <= AttributeDefinition.MaximumTextLength
                && !trimmed.Any(char.IsControl) => new BsonString(trimmed),
            AttributeType.Choice when definition.Options.Contains(text) => new BsonString(text),
            _ => null,
        };
    }

    public static BsonValue? ReadNumber(AttributeDefinition definition, long number) =>
        definition.Type == AttributeType.Number && number >= definition.Minimum && number <= definition.Maximum
            ? new BsonInt64(number)
            : null;

    private static BsonValue? Read(AttributeDefinition definition, JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => ReadText(definition, value.GetString()!),
        JsonValueKind.Number when value.TryGetInt64(out var number) => ReadNumber(definition, number),
        JsonValueKind.True or JsonValueKind.False when definition.Type == AttributeType.Boolean =>
            BsonBoolean.Create(value.GetBoolean()),
        _ => null,
    };

    private static bool IsEmpty(JsonElement value) =>
        value.ValueKind == JsonValueKind.Null
        || (value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(value.GetString()));
}
