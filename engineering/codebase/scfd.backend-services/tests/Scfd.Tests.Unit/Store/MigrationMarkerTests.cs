using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Tests.Unit.Store;

/// <summary>The markers of a migration file, which the migrator records and an older release is judged by.</summary>
public sealed class MigrationMarkerTests
{
    /// <summary>The last file that was applied before the contract marker was asked for.</summary>
    private const string LastUnmarked = "091";

    private const string Marker = "-- @contract since=";

    /// <summary>The first release that no longer reads what each contract file removes, by file.</summary>
    private static readonly Dictionary<string, string> Releases = new()
    {
        ["092-host-source-availability"] = "v0.4.32",
        ["102-robots-per-origin"] = "v0.4.32",
        ["103-scope-first-seen"] = "v0.4.32",
        ["104-subject-names"] = "v0.4.30",
        ["106-stored-member-names"] = "v0.4.1",
        ["108-subject-name-index"] = "v0.4.30",
        ["109-post-search-terms"] = "v0.4.32",
        ["111-overview-count-indexes"] = "v0.4.32",
        ["114-drop-source-pause"] = "v0.4.32",
        ["116-drop-enumeration-complete"] = "v0.4.32",
    };

    [Fact]
    public void Apply_ShouldNameTheFirstReleaseThatCanRunIt_WhenTheFileIsAContract()
    {
        var stated = Files().SelectMany(file => file.Value.Split('\n')
                .Where(line => line.StartsWith(Marker, StringComparison.Ordinal))
                .Select(line => (Migration: file.Key.Split('/')[1], Release: line[Marker.Length..].Trim())))
            .ToDictionary(marker => marker.Migration, marker => marker.Release);

        stated.Should().BeEquivalentTo(Releases);
    }

    [Fact]
    public void Apply_ShouldCarryTheContractMarker_WhenTheFileIsAllowedToContract()
    {
        var files = Files();

        files.Should().NotBeEmpty();
        // The lint accepts either line; without the marker an older release still starts on the narrowed schema.
        files.Where(file => file.Value.Contains("-- lint-allow: expand-only", StringComparison.Ordinal)
                && !file.Value.Contains(Marker, StringComparison.Ordinal))
            .Select(file => file.Key).Should().BeEmpty();
    }

    private static Dictionary<string, string> Files() => typeof(ScfdModuleAssembly).Assembly.GetManifestResourceNames()
        .Where(name => name.StartsWith("Migrations/", StringComparison.Ordinal) && name.EndsWith("/Apply.sql", StringComparison.Ordinal)
            && string.CompareOrdinal(name["Migrations/".Length..][..3], LastUnmarked) > 0)
        .ToDictionary(name => name, Read);

    private static string Read(string resource)
    {
        using var reader = new StreamReader(typeof(ScfdModuleAssembly).Assembly.GetManifestResourceStream(resource)!);

        return reader.ReadToEnd();
    }
}
