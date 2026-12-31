using AwesomeAssertions;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Testing.Enums;

namespace Scfd.Tests.Migrations;

/// <summary>Guards the next rename of a stored member: the member snapshot names every jsonb column.</summary>
public sealed class StoredMemberNameTests
{
    [Fact]
    public async Task JsonColumns_ShouldAllBeInTheStoredMemberSnapshot()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("stored_member_names");
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        var columns = await connection.ReadAllAsync(null, """
            SELECT c.relname || '.' || a.attname FROM pg_attribute a JOIN pg_class c ON c.oid = a.attrelid
            WHERE c.relnamespace = 'scfd'::regnamespace AND c.relkind IN ('r', 'p') AND NOT c.relispartition
                AND a.atttypid IN ('json'::regtype, 'jsonb'::regtype) AND NOT a.attisdropped
            """, row => row.GetString(0), CancellationToken.None);
        var listed = SnapshotFile.Parse(SnapshotFile.ReadLines("Snapshots/stored-members.txt")).Select(line => line.Split(':', ' ')[0]).ToHashSet();

        columns.Should().NotBeEmpty();
        columns.Except(listed).Should().BeEmpty(
            "StoredDocuments.cs in Scfd.Tests.Architecture names what a jsonb column holds, so that renaming a member asks for a migration");
        listed.Except(columns).Should().BeEmpty("a line for a column the store does not have guards nothing");
    }
}
