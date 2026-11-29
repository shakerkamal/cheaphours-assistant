using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CheapHours.Assistant.Tests.Contracts;

/// <summary>The record in <c>contracts/openapi.v1.source.json</c> of where the contract copy came from.</summary>
internal sealed partial record ContractSource(string Repository, string Commit, string Path, string Sha256)
{
    public const string SyncCommand = "scripts/sync-contract.sh";

    public static ContractSource Read(string recordPath)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(recordPath));
        var root = document.RootElement;
        return new ContractSource(
            Text(root, "repository"),
            Text(root, "commit"),
            Text(root, "path"),
            Text(root, "sha256"));
    }

    /// <summary>Format problems with the record itself, one message each.</summary>
    public IReadOnlyList<string> FormatProblems()
    {
        var problems = new List<string>();
        if (!RepositoryPattern().IsMatch(Repository))
        {
            problems.Add($"repository '{Repository}' is not owner/name.");
        }

        if (!CommitPattern().IsMatch(Commit))
        {
            problems.Add($"commit '{Commit}' is not 40 lowercase hex characters.");
        }

        if (Path != "docs/api/openapi.v1.json")
        {
            problems.Add($"path '{Path}' is not docs/api/openapi.v1.json.");
        }

        if (!HashPattern().IsMatch(Sha256))
        {
            problems.Add($"sha256 '{Sha256}' is not 64 lowercase hex characters.");
        }

        return problems;
    }

    /// <summary>Null when the bytes hash to the recorded value; otherwise a message naming both hashes.</summary>
    public string? HashMismatch(byte[] contract)
    {
        var actual = Convert.ToHexStringLower(SHA256.HashData(contract));
        return actual == Sha256
            ? null
            : $"contracts/openapi.v1.json hashes to {actual}, but contracts/openapi.v1.source.json records {Sha256} " +
              $"(from {Repository}@{Commit}). The copy was changed by hand; run {SyncCommand} to copy it from CheapHours.";
    }

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";

    [GeneratedRegex(@"^[\w.-]+/[\w.-]+$")]
    private static partial Regex RepositoryPattern();

    [GeneratedRegex("^[0-9a-f]{40}$")]
    private static partial Regex CommitPattern();

    [GeneratedRegex("^[0-9a-f]{64}$")]
    private static partial Regex HashPattern();
}
