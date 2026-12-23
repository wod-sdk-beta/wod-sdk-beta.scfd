using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Tests.Unit.Store;

/// <summary>The markers of a migration file, which the migrator records and an older release is judged by.</summary>
public sealed class MigrationMarkerTests
{
    /// <summary>The last file that was applied before the contract marker was asked for.</summary>
    private const string LastUnmarked = "091";

    [Fact]
    public void Apply_ShouldCarryTheContractMarker_WhenTheFileIsAllowedToContract()
    {
        var files = typeof(ScfdModuleAssembly).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("Migrations/", StringComparison.Ordinal) && name.EndsWith("/Apply.sql", StringComparison.Ordinal)
                && string.CompareOrdinal(name["Migrations/".Length..][..3], LastUnmarked) > 0)
            .ToDictionary(name => name, Read);

        files.Should().NotBeEmpty();
        // The lint accepts either line; without the marker an older release still starts on the narrowed schema.
        files.Where(file => file.Value.Contains("-- lint-allow: expand-only", StringComparison.Ordinal)
                && !file.Value.Contains("-- @contract since=", StringComparison.Ordinal))
            .Select(file => file.Key).Should().BeEmpty();
    }

    private static string Read(string resource)
    {
        using var reader = new StreamReader(typeof(ScfdModuleAssembly).Assembly.GetManifestResourceStream(resource)!);

        return reader.ReadToEnd();
    }
}
