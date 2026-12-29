namespace BidHub.Catalog.Domain;

internal enum AttributeType
{
    Text,
    Number,
    Choice,
    Boolean,
}

internal sealed record AttributeDefinition(string Key, string Name, AttributeType Type, bool IsRequired)
{
    public const int MaximumTextLength = 100;

    public long Minimum { get; private init; }

    public long Maximum { get; private init; }

    public string[] Options { get; private init; } = [];

    public static AttributeDefinition Text(string key, string name, bool required = false) =>
        new(key, name, AttributeType.Text, required);

    public static AttributeDefinition Number(string key, string name, long minimum, long maximum, bool required = false) =>
        new(key, name, AttributeType.Number, required) { Minimum = minimum, Maximum = maximum };

    public static AttributeDefinition Choice(string key, string name, params string[] options) =>
        new(key, name, AttributeType.Choice, true) { Options = options };

    public static AttributeDefinition Boolean(string key, string name, bool required = false) =>
        new(key, name, AttributeType.Boolean, required);
}

internal sealed record Category(string Key, string Name, AttributeDefinition[] Attributes)
{
    public AttributeDefinition? FindAttribute(string key) =>
        Attributes.SingleOrDefault(attribute => attribute.Key == key);
}

internal static class Categories
{
    public static readonly Category[] All =
    [
        new("furniture", "Furniture",
        [
            AttributeDefinition.Choice("type", "Type", "Chair", "Table", "Cabinet", "Desk", "Bed", "Other"),
            AttributeDefinition.Text("material", "Material", required: true),
            Year(),
            AttributeDefinition.Number("widthCm", "Width, cm", 1, 1000),
            AttributeDefinition.Boolean("restored", "Restored"),
        ]),
        new("lighting", "Lighting",
        [
            AttributeDefinition.Choice(
                "type", "Type", "Table lamp", "Floor lamp", "Chandelier", "Candelabrum", "Other"),
            AttributeDefinition.Text("material", "Material", required: true),
            Year(),
            AttributeDefinition.Number("lights", "Number of lights", 1, 200),
            AttributeDefinition.Boolean("electrified", "Electrified"),
        ]),
        new("ceramics", "Ceramics",
        [
            AttributeDefinition.Choice("type", "Type", "Vase", "Bowl", "Plate", "Figure", "Teaware", "Other"),
            AttributeDefinition.Text("origin", "Origin", required: true),
            Year(),
            AttributeDefinition.Number("heightCm", "Height, cm", 1, 500),
            AttributeDefinition.Boolean("restored", "Restored"),
        ]),
        new("glass", "Glass",
        [
            AttributeDefinition.Choice("technique", "Technique", "Blown", "Cut", "Pressed", "Leaded", "Other"),
            AttributeDefinition.Text("maker", "Maker"),
            Year(),
            AttributeDefinition.Number("heightCm", "Height, cm", 1, 500),
        ]),
        new("instruments", "Instruments",
        [
            AttributeDefinition.Choice("type", "Type", "String", "Wind", "Keyboard", "Percussion", "Scientific"),
            AttributeDefinition.Text("maker", "Maker"),
            Year(),
            AttributeDefinition.Boolean("working", "In working order", required: true),
        ]),
        new("clocks-and-watches", "Clocks and watches",
        [
            AttributeDefinition.Choice(
                "type", "Type", "Wristwatch", "Pocket watch", "Mantel clock", "Wall clock", "Longcase clock"),
            AttributeDefinition.Choice("movement", "Movement", "Mechanical", "Automatic", "Quartz"),
            AttributeDefinition.Text("maker", "Maker"),
            Year(),
            AttributeDefinition.Boolean("working", "In working order", required: true),
        ]),
        new("jewels-and-objects", "Jewels and objects",
        [
            AttributeDefinition.Choice("metal", "Metal", "Gold", "Silver", "Platinum", "Gilt", "None"),
            AttributeDefinition.Text("stone", "Main stone"),
            AttributeDefinition.Number("weightGrams", "Weight, g", 1, 100_000),
            AttributeDefinition.Boolean("hallmarked", "Hallmarked"),
        ]),
        new("arms-and-armour", "Arms and armour",
        [
            AttributeDefinition.Choice("type", "Type", "Armour", "Helmet", "Shield", "Sword", "Dagger", "Other"),
            AttributeDefinition.Text("material", "Material", required: true),
            AttributeDefinition.Text("origin", "Origin"),
            Year(),
        ]),
    ];

    public static Category? Find(string? key) => All.SingleOrDefault(category => category.Key == key);

    private static AttributeDefinition Year() => AttributeDefinition.Number("year", "Year", 1, 2100);
}
