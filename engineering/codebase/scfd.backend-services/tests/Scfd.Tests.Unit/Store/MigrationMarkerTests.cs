using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Tests.Unit.Store;

/// <summary>The markers of a migration file, which the migrator records and an older release is judged by.</summary>
public sealed class MigrationMarkerTests
{
    private const string Marker = "-- @contract since=";

    /// <summary>The first release that no longer reads what each contract file removes, by file.</summary>
    private static readonly Dictionary<string, string> Releases = [];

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

    private static Dictionary<string, string> Files()
    {
        return typeof(ScfdModuleAssembly).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("Migrations/", StringComparison.Ordinal) && name.EndsWith("/Apply.sql", StringComparison.Ordinal))
            .ToDictionary(name => name, Read);
    }

    private static string Read(string resource)
    {
        using var reader = new StreamReader(typeof(ScfdModuleAssembly).Assembly.GetManifestResourceStream(resource)!);

        return reader.ReadToEnd();
    }
}
