namespace CheapHours.Assistant.Tests.Contracts;

/// <summary>The contract copy is exactly what its source record says it is.</summary>
public sealed class ContractSourceTests
{
    [Fact]
    public void The_source_record_names_a_repository_a_commit_and_the_path()
    {
        var problems = ContractSource.Read(RepoLayout.ContractSourcePath).FormatProblems();

        Assert.True(problems.Count == 0, "contracts/openapi.v1.source.json: " + string.Join(' ', problems));
    }

    [Fact]
    public void The_checked_out_copy_hashes_to_the_recorded_value()
    {
        var source = ContractSource.Read(RepoLayout.ContractSourcePath);

        var mismatch = source.HashMismatch(File.ReadAllBytes(RepoLayout.ContractPath));

        Assert.True(mismatch is null, mismatch);
    }

    [Fact]
    public void The_copy_has_LF_line_endings()
    {
        var bytes = File.ReadAllBytes(RepoLayout.ContractPath);

        Assert.DoesNotContain((byte)'\r', bytes);
    }

    [Fact]
    public void A_changed_byte_names_both_hashes_and_the_sync_script()
    {
        var source = ContractSource.Read(RepoLayout.ContractSourcePath);
        var planted = File.ReadAllBytes(RepoLayout.ContractPath);
        planted[planted.Length / 2] ^= 0x01;

        var mismatch = source.HashMismatch(planted);

        Assert.NotNull(mismatch);
        Assert.Contains(source.Sha256, mismatch, StringComparison.Ordinal);
        Assert.Matches("hashes to [0-9a-f]{64}", mismatch);
        Assert.DoesNotContain($"hashes to {source.Sha256}", mismatch, StringComparison.Ordinal);
        Assert.Contains(ContractSource.SyncCommand, mismatch, StringComparison.Ordinal);
    }
}
