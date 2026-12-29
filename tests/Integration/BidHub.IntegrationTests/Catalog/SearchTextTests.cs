using BidHub.Catalog.Domain;
using Xunit;

namespace BidHub.IntegrationTests.Catalog;

public sealed class SearchTextTests
{
    [Theory]
    [InlineData("Cloisonné TEAPOT", "cloisonne teapot")]
    [InlineData("Cloisonne\u0301", "cloisonne")]
    [InlineData("Émile Gallé, Łódź, Meißen, Rørstrand", "emile galle, lodz, meissen, rorstrand")]
    [InlineData("Œuvre 1812", "oeuvre 1812")]
    public void Accents_and_case_are_removed(string text, string expected) =>
        Assert.Equal(expected, SearchText.Normalize(text));
}
