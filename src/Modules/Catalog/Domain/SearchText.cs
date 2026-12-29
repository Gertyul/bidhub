using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using MongoDB.Bson;

namespace BidHub.Catalog.Domain;

internal static class SearchText
{
    private static readonly FrozenDictionary<char, string> PlainLetters = new Dictionary<string, string>
    {
        ["a"] = "àáâãäåāăąǎ",
        ["ae"] = "æ",
        ["c"] = "çćĉċč",
        ["d"] = "ďđð",
        ["e"] = "èéêëēĕėęě",
        ["g"] = "ĝğġģ",
        ["h"] = "ĥħ",
        ["i"] = "ìíîïĩīĭįıǐ",
        ["j"] = "ĵ",
        ["k"] = "ķ",
        ["l"] = "ĺļľŀł",
        ["n"] = "ñńņňŋ",
        ["o"] = "òóôõöøōŏőǒ",
        ["oe"] = "œ",
        ["r"] = "ŕŗř",
        ["s"] = "śŝşšș",
        ["ss"] = "ß",
        ["t"] = "ţťŧț",
        ["th"] = "þ",
        ["u"] = "ùúûüũūŭůűųǔ",
        ["w"] = "ŵ",
        ["y"] = "ýÿŷ",
        ["z"] = "źżž",
    }
        .SelectMany(pair => pair.Value, (pair, letter) => (Letter: letter, Plain: pair.Key))
        .ToFrozenDictionary(x => x.Letter, x => x.Plain);

    public static string From(string title, string? description, BsonDocument attributes) =>
        Normalize(string.Join(
            '\n',
            [title, description, .. attributes.Values.Where(value => value.IsString).Select(value => value.AsString)]));

    public static string Normalize(string text)
    {
        var result = new StringBuilder(text.Length);

        foreach (var character in text)
        {
            var letter = char.ToLowerInvariant(character);

            if (PlainLetters.TryGetValue(letter, out var plain))
            {
                result.Append(plain);
            }
            else if (CharUnicodeInfo.GetUnicodeCategory(letter) != UnicodeCategory.NonSpacingMark)
            {
                result.Append(letter);
            }
        }

        return result.ToString();
    }
}
