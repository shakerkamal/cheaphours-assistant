namespace CheapHours.Assistant.Tests;

/// <summary>Where the repository's files are, found from the test binaries by the solution file.</summary>
internal static class RepoLayout
{
    public const string RootMarker = "CheapHours.Assistant.slnx";

    public static string RepoRoot { get; } = FindRepoRoot();

    /// <summary>The committed copy of CheapHours's public contract.</summary>
    public static string ContractPath { get; } = Path.Combine(RepoRoot, "contracts", "openapi.v1.json");

    /// <summary>Where the copy came from: repository, commit, path and hash.</summary>
    public static string ContractSourcePath { get; } = Path.Combine(RepoRoot, "contracts", "openapi.v1.source.json");

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, RootMarker)))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException($"No {RootMarker} above {AppContext.BaseDirectory}.");
    }
}
