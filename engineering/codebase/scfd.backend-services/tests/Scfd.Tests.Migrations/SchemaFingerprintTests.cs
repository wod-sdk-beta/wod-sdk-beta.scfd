using Scfd.Tests.Shared;

namespace Scfd.Tests.Migrations;

/// <summary>The schema the last migration leaves, held as text so that a change to it shows in review.</summary>
public sealed class SchemaFingerprintTests
{
    [Fact]
    public async Task Schema_ShouldMatchTheApprovedDump_AfterTheLastMigration()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("schema_dump");

        ApprovedFile.Verify("schema.txt", await SchemaDump.ReadAsync(database));
    }
}
