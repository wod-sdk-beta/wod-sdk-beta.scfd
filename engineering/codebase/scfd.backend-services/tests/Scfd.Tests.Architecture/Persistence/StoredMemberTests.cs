using WoD.Sdk.Beta.Be.Testing.Enums;

namespace Scfd.Tests.Architecture.Persistence;

/// <summary>A member of a stored document keeps its name until a migration renames it in the stored rows.</summary>
public sealed class StoredMemberTests
{
    private const string Approved = "Persistence/Snapshots/stored-members.txt";

    [Fact]
    public void StoredMembers_ShouldKeepEveryApprovedName()
    {
        var lines = Lines();
        var gone = SnapshotFile.Parse(SnapshotFile.ReadLines(Approved)).Except(lines, StringComparer.Ordinal).ToList();

        Assert.True(gone.Count == 0,
            $"""
            These names are gone from documents scfd already stores:
            {string.Join('\n', gone.Select(line => $"{line} (stored in {string.Join(", ", Holders(line.Split(": ", 2)[0], lines).Distinct())})"))}
            Add a migration that rewrites the stored rows first, then update {Approved}.
            """);
    }

    [Fact]
    public void StoredMembers_ShouldBeInTheSnapshot()
    {
        var added = Lines().Except(SnapshotFile.Parse(SnapshotFile.ReadLines(Approved)), StringComparer.Ordinal).ToList();

        Assert.True(added.Count == 0,
            $"""
            Add these lines to {Approved}; a line that replaces another needs a migration first:
            {string.Join('\n', added)}
            """);
    }

    private static List<string> Lines()
    {
        return [.. StoredDocuments.All.SelectMany(document => document.Members(StoredDocuments.All))];
    }

    /// <summary>Finds every column that holds a document, itself or inside another one.</summary>
    private static IEnumerable<string> Holders(string document, List<string> lines)
    {
        return lines
            .Where(line => line.EndsWith($" = {document}", StringComparison.Ordinal))
            .SelectMany(line => Holders(line.Split(": ", 2)[0], lines))
            .Prepend($"scfd.{document}");
    }
}
