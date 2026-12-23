using Xunit;

namespace BidHub.UnitTests.Conventions;

public sealed class CommentTests
{
    [Fact]
    public void Repository_code_has_no_comments()
    {
        var root = RepositoryFiles.FindRoot();
        var files = RepositoryFiles.List(root);
        var sources = files.Where(RepositoryFiles.IsCheckedCSharp).ToList();
        var projects = files.Where(RepositoryFiles.IsCheckedProjectFile).ToList();

        var comments = Locate(root, sources, CommentFinder.FindInCSharp)
            .Concat(Locate(root, projects, CommentFinder.FindInXml))
            .ToList();

        Assert.NotEmpty(sources);
        Assert.NotEmpty(projects);
        Assert.True(comments.Count == 0, $"Remove the comments:\n{string.Join('\n', comments)}");
    }

    [Theory]
    [InlineData("class A;\n// note")]
    [InlineData("class A;\n/* note */")]
    [InlineData("class A;\n/// <summary>Note</summary>\nclass B;")]
    [InlineData("class A;\n/** note */\nclass B;")]
    [InlineData("class A;\nclass B { string Url = \"https://bidhub.test\"; } // note")]
    [InlineData("class A;\n#pragma warning disable CS0168 // note")]
    public void Comment_in_code_is_found(string source) =>
        Assert.Equal([2], CommentFinder.FindInCSharp(source));

    [Theory]
    [InlineData("class A { string Url = \"https://bidhub.test\"; }")]
    [InlineData("class A { string Url = \"//evil.test\"; }")]
    [InlineData("class A { string Text = \"/* text */\"; }")]
    [InlineData("class A { string Text = \"\"\"\n// text\n\"\"\"; }")]
    [InlineData("class A { string Text = $\"//{1}\"; }")]
    public void Comment_marker_in_a_string_is_ignored(string source) =>
        Assert.Empty(CommentFinder.FindInCSharp(source));

    [Fact]
    public void Comment_in_a_project_file_is_found() =>
        Assert.Equal([3], CommentFinder.FindInXml("<Project>\n<!-- note -->\n</Project>"));

    [Fact]
    public void Project_file_without_comments_is_accepted() =>
        Assert.Empty(CommentFinder.FindInXml("<Project Url=\"https://bidhub.test\" />"));

    [Theory]
    [InlineData("src/BidHub.Api/Program.cs", true)]
    [InlineData("src/BidHub.Api/MigrationsPage.cs", true)]
    [InlineData("src/Modules/Identity/Infrastructure/Migrations/Initial.cs", false)]
    [InlineData("src/BidHub.Api/obj/Debug/Generated.cs", false)]
    [InlineData("src/BidHub.Api/bin/Debug/Generated.cs", false)]
    [InlineData("src/BidHub.Api/appsettings.json", false)]
    public void Only_handwritten_code_is_checked(string path, bool expected) =>
        Assert.Equal(expected, RepositoryFiles.IsCheckedCSharp(path));

    private static IEnumerable<string> Locate(
        string root,
        IEnumerable<string> paths,
        Func<string, IReadOnlyList<int>> find) =>
        paths.SelectMany(path => find(File.ReadAllText(Path.Combine(root, path))).Select(line => $"{path}:{line}"));
}
