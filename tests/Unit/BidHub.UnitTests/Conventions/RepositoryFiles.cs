namespace BidHub.UnitTests.Conventions;

public static class RepositoryFiles
{
    private const string SolutionFile = "BidHub.slnx";
    private static readonly string[] SourceFolders = ["src", "tests"];
    private static readonly string[] BuildOutputFolders = ["bin", "obj"];
    private static readonly string[] ProjectExtensions = [".csproj", ".props", ".targets", ".slnx"];

    public static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, SolutionFile)))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException($"{SolutionFile} was not found.");
    }

    public static IReadOnlyList<string> List(string root) =>
        Directory.EnumerateFiles(root)
            .Concat(SourceFolders.SelectMany(folder =>
                Directory.EnumerateFiles(Path.Combine(root, folder), "*", SearchOption.AllDirectories)))
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .ToList();

    public static bool IsCheckedCSharp(string path) =>
        path.EndsWith(".cs", StringComparison.Ordinal) && !IsInFolder(path, [.. BuildOutputFolders, "Migrations"]);

    public static bool IsCheckedProjectFile(string path) =>
        ProjectExtensions.Contains(Path.GetExtension(path)) && !IsInFolder(path, BuildOutputFolders);

    private static bool IsInFolder(string path, string[] folders) =>
        path.Split('/').SkipLast(1).Any(folders.Contains);
}
