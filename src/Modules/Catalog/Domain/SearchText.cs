using System.Globalization;
using System.Text;

namespace BidHub.Catalog.Domain;

internal static class SearchText
{
    public static string From(string title, string? description) => Normalize($"{title}\n{description}");

    public static string Normalize(string text) =>
        new([
            .. text.Normalize(NormalizationForm.FormD)
                .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                .Select(char.ToLowerInvariant),
        ]);
}
