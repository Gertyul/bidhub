using System.Xml;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace BidHub.UnitTests.Conventions;

public static class CommentFinder
{
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Preview, DocumentationMode.None);

    public static IReadOnlyList<int> FindInCSharp(string source) =>
        CSharpSyntaxTree.ParseText(source, ParseOptions)
            .GetRoot()
            .DescendantTrivia(descendIntoTrivia: true)
            .Where(IsComment)
            .Select(trivia => trivia.GetLocation().GetLineSpan().StartLinePosition.Line + 1)
            .ToList();

    public static IReadOnlyList<int> FindInXml(string source) =>
        XDocument.Parse(source, LoadOptions.SetLineInfo)
            .DescendantNodes()
            .OfType<XComment>()
            .Select(comment => ((IXmlLineInfo)comment).LineNumber)
            .ToList();

    private static bool IsComment(SyntaxTrivia trivia) =>
        trivia.Kind() is SyntaxKind.SingleLineCommentTrivia or SyntaxKind.MultiLineCommentTrivia;
}
