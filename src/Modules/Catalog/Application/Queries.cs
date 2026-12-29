using System.Globalization;
using BidHub.Catalog.Domain;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using MongoDB.Bson;

namespace BidHub.Catalog.Application;

internal enum LotSort
{
    EndingSoon,
    StartingSoon,
    Newest,
    PriceAsc,
    PriceDesc,
}

internal sealed record Paging(int Page, int PageSize)
{
    public const int DefaultPageSize = 24;
    public const int MaximumPageSize = 48;
    public const int MaximumPage = 1000;

    public int Offset => (Page - 1) * PageSize;
}

internal sealed record AttributeFilter(string Key, BsonValue? Value, long? From, long? To);

internal interface IParsedQuery
{
    IReadOnlyList<ValidationFailure> Failures { get; }
}

internal sealed class ParsedQueryValidator<T> : AbstractValidator<T>
    where T : IParsedQuery
{
    public ParsedQueryValidator() =>
        RuleFor(x => x).Custom((query, context) =>
        {
            foreach (var failure in query.Failures)
            {
                context.AddFailure(failure);
            }
        });
}

internal sealed record LotSearchQuery(
    Paging Paging,
    LotSort Sort,
    string[] Words,
    Category? Category,
    long? MinPriceCents,
    long? MaxPriceCents,
    DateTimeOffset? StartsFrom,
    DateTimeOffset? StartsTo,
    IReadOnlyList<AttributeFilter> Attributes,
    IReadOnlyList<ValidationFailure> Failures) : IParsedQuery
{
    private const string AttributePrefix = "attributes.";
    private const string FromSuffix = ".from";
    private const string ToSuffix = ".to";

    public static ValueTask<LotSearchQuery?> BindAsync(HttpContext context)
    {
        var reader = new QueryReader(context.Request.Query);
        var paging = reader.ReadPaging();
        var sort = reader.ReadEnum("sort", LotSort.EndingSoon);
        var words = reader.ReadWords("search");
        var category = ReadCategory(reader);
        var minPrice = reader.ReadNumber("minPriceCents", 0, LotTerms.MaximumPriceCents);
        var maxPrice = reader.ReadNumber("maxPriceCents", 0, LotTerms.MaximumPriceCents);
        var startsFrom = reader.ReadTime("startsFrom");
        var startsTo = reader.ReadTime("startsTo");
        var attributes = ReadAttributes(reader, category);
        reader.RejectUnread();

        return ValueTask.FromResult<LotSearchQuery?>(new(
            paging, sort, words, category, minPrice, maxPrice, startsFrom, startsTo, attributes, reader.Failures));
    }

    private static Category? ReadCategory(QueryReader reader)
    {
        if (reader.Read("category") is not { } key)
        {
            return null;
        }

        var category = Categories.Find(key);

        if (category is null)
        {
            reader.Fail("category", "'Category' is not a known category.");
        }

        return category;
    }

    private static List<AttributeFilter> ReadAttributes(QueryReader reader, Category? category)
    {
        var filters = new List<AttributeFilter>();

        if (category is null)
        {
            return filters;
        }

        foreach (var attribute in category.Attributes)
        {
            var name = AttributePrefix + attribute.Key;

            if (attribute.Type == AttributeType.Number)
            {
                var exact = reader.ReadNumber(name, attribute.Minimum, attribute.Maximum);
                var from = reader.ReadNumber(name + FromSuffix, attribute.Minimum, attribute.Maximum);
                var to = reader.ReadNumber(name + ToSuffix, attribute.Minimum, attribute.Maximum);

                if ((exact ?? from ?? to) is not null)
                {
                    filters.Add(new(attribute.Key, null, exact ?? from, exact ?? to));
                }
            }
            else if (reader.Read(name) is { } text)
            {
                var value = attribute.Type == AttributeType.Boolean
                    ? ReadBoolean(text)
                    : LotAttributes.ReadText(attribute, text);

                if (value is null)
                {
                    reader.Fail(name, LotAttributes.Describe(attribute));
                }
                else
                {
                    filters.Add(new(attribute.Key, value, null, null));
                }
            }
        }

        return filters;
    }

    private static BsonBoolean? ReadBoolean(string text) => text switch
    {
        "true" => BsonBoolean.True,
        "false" => BsonBoolean.False,
        _ => null,
    };
}

internal sealed record OwnLotsQuery(Paging Paging, LotStatus? Status, IReadOnlyList<ValidationFailure> Failures)
    : IParsedQuery
{
    public static ValueTask<OwnLotsQuery?> BindAsync(HttpContext context)
    {
        var reader = new QueryReader(context.Request.Query);
        var paging = reader.ReadPaging();
        var status = reader.ReadEnum<LotStatus>("status");
        reader.RejectUnread();

        return ValueTask.FromResult<OwnLotsQuery?>(new(paging, status, reader.Failures));
    }
}

internal sealed record ReviewQueueQuery(Paging Paging, IReadOnlyList<ValidationFailure> Failures) : IParsedQuery
{
    public static ValueTask<ReviewQueueQuery?> BindAsync(HttpContext context)
    {
        var reader = new QueryReader(context.Request.Query);
        var paging = reader.ReadPaging();
        reader.RejectUnread();

        return ValueTask.FromResult<ReviewQueueQuery?>(new(paging, reader.Failures));
    }
}

internal sealed class QueryReader(IQueryCollection query)
{
    private const int MaximumSearchLength = 100;

    private readonly List<ValidationFailure> _failures = [];
    private readonly HashSet<string> _read = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<ValidationFailure> Failures => _failures;

    public void Fail(string name, string message) => _failures.Add(new(name, message));

    public string? Read(string name)
    {
        _read.Add(name);

        if (!query.TryGetValue(name, out var values))
        {
            return null;
        }

        if (values.Count > 1)
        {
            Fail(name, $"'{name}' must be given once.");

            return null;
        }

        return string.IsNullOrWhiteSpace(values[0]) ? null : values[0];
    }

    public Paging ReadPaging() => new(
        (int)(ReadNumber("page", 1, Paging.MaximumPage) ?? 1),
        (int)(ReadNumber("pageSize", 1, Paging.MaximumPageSize) ?? Paging.DefaultPageSize));

    public long? ReadNumber(string name, long minimum, long maximum)
    {
        if (Read(name) is not { } text)
        {
            return null;
        }

        if (long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            && number >= minimum
            && number <= maximum)
        {
            return number;
        }

        Fail(name, $"'{name}' must be a whole number from {minimum} to {maximum}.");

        return null;
    }

    public DateTimeOffset? ReadTime(string name)
    {
        if (Read(name) is not { } text)
        {
            return null;
        }

        if (DateTimeOffset.TryParse(
            text,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var time))
        {
            return time;
        }

        Fail(name, $"'{name}' must be a date and time in ISO 8601 format.");

        return null;
    }

    public T ReadEnum<T>(string name, T fallback)
        where T : struct, Enum => ReadEnum<T>(name) ?? fallback;

    public T? ReadEnum<T>(string name)
        where T : struct, Enum
    {
        if (Read(name) is not { } text)
        {
            return null;
        }

        foreach (var value in Enum.GetValues<T>())
        {
            if (string.Equals(value.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        Fail(name, $"'{name}' must be one of: {string.Join(", ", Enum.GetNames<T>())}.");

        return null;
    }

    public string[] ReadWords(string name)
    {
        if (Read(name) is not { } text)
        {
            return [];
        }

        var words = new string([.. SearchText.Normalize(text).Select(character => char.IsLetterOrDigit(character) ? character : ' ')])
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (text.Length <= MaximumSearchLength && words.Length > 0)
        {
            return words;
        }

        Fail(name, $"'{name}' must contain letters or digits and be at most {MaximumSearchLength} characters long.");

        return [];
    }

    public void RejectUnread()
    {
        foreach (var name in query.Keys.Where(name => !_read.Contains(name)))
        {
            Fail(name, "This filter does not exist or needs another category.");
        }
    }
}
