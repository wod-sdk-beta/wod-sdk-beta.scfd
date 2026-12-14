using Npgsql;

namespace Scfd.Tests.Conformance.Posts;

/// <summary>Writes a catalog entry's off state into PostgreSQL as an operator's switch leaves it.</summary>
internal static class CatalogEntrySeedWriter
{
    private const string EntryKey = "conformance.off";

    /// <summary>Files a source under the entry and records the entry as off.</summary>
    /// <param name="connectionString">The database's connection string.</param>
    /// <param name="contentSourceId">The source the entry covers.</param>
    internal static async Task TurnOffAsync(string connectionString, Guid contentSourceId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            UPDATE scfd.content_source_settings SET catalog_key=@key WHERE content_source_id=@id;
            INSERT INTO scfd.catalog_sources(key,is_turned_on,updated_by) VALUES(@key,false,'conformance')
            ON CONFLICT(key) DO UPDATE SET is_turned_on=false
            """, connection);
        command.Parameters.AddWithValue("key", EntryKey);
        command.Parameters.AddWithValue("id", contentSourceId);
        await command.ExecuteNonQueryAsync();
    }
}
