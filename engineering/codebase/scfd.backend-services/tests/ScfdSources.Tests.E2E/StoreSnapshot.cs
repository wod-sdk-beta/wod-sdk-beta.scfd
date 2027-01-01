using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Npgsql;

namespace ScfdSources.Tests.E2E;

/// <summary>Holds every row of every table of the store schema at one moment, to compare it with another moment.</summary>
internal sealed class StoreSnapshot
{
    private readonly IReadOnlyDictionary<string, IReadOnlyList<StoreRow>> _tables;

    private StoreSnapshot(IReadOnlyDictionary<string, IReadOnlyList<StoreRow>> tables)
    {
        _tables = tables;
    }

    /// <summary>Reads every row of every table in the <c>scfd</c> schema of the database a host runs over.</summary>
    /// <param name="host">The host.</param>
    internal static async Task<StoreSnapshot> TakeAsync(WebApplication host)
    {
        await using var connection = new NpgsqlConnection(host.Configuration["DatabaseSettings:ConnectionString"]!);
        await connection.OpenAsync();
        var names = new List<string>();
        await using (var list = new NpgsqlCommand(
            "SELECT table_name FROM information_schema.tables WHERE table_schema = 'scfd' AND table_type = 'BASE TABLE' ORDER BY table_name", connection))
        await using (var reader = await list.ExecuteReaderAsync())
            while (await reader.ReadAsync())
                names.Add(reader.GetString(0));

        var tables = new Dictionary<string, IReadOnlyList<StoreRow>>();
        foreach (string name in names)
        {
            var rows = new List<StoreRow>();
            await using var command = new NpgsqlCommand($"SELECT t.xmin::text, to_jsonb(t)::text FROM scfd.\"{name}\" t ORDER BY 2", connection);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                rows.Add(new StoreRow(reader.GetString(0), JsonDocument.Parse(reader.GetString(1)).RootElement.Clone()));
            tables[name] = rows;
        }

        return new StoreSnapshot(tables);
    }

    /// <summary>Gets the rows of one table.</summary>
    /// <param name="table">The table's name.</param>
    internal IReadOnlyList<StoreRow> Rows(string table)
    {
        return _tables[table];
    }

    /// <summary>Lists the tables whose rows differ from an earlier snapshot, by row version or by any column.</summary>
    /// <param name="earlier">The snapshot to compare with.</param>
    internal IReadOnlyList<string> ChangedSince(StoreSnapshot earlier)
    {
        return [.. _tables.Keys.Where(table => !_tables[table].Select(row => row.Signature).SequenceEqual(earlier._tables[table].Select(row => row.Signature)))];
    }
}
