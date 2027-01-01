using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;

namespace Scfd.Tests.Migrations;

/// <summary>What the EF model says about the store, against the catalog the last migration leaves.</summary>
public sealed class EfModelCatalogTests
{
    // Each difference that stands, with why it loses and refuses nothing. A new one is a mapping to fix.
    private static readonly string[] Accepted =
    [
        // The entity reads a seeded row's key; nothing inserts one.
        "scfd.check_policies.methods is required by the store and the model does not map it",
        "scfd.check_policies.policy is required by the store and the model does not map it",
        "scfd.check_policies.description is required by the store and the model does not map it",
        // The store pairs the parent's id with its key; the model maps both columns and joins on the id.
        "fk_content_sources_content_publisher joins (content_publisher_id) in the model and (content_publisher_id, content_publisher_key) in the store",
        "fk_content_source_categories_content_source joins (content_source_id) in the model and (content_source_id, content_source_key) in the store",
        // Indexes EF assumes under a foreign key; it never creates one.
        "scfd.pipelines has no index ix_pipelines_content_source_id, which EF assumes for a foreign key",
        "scfd.content_sources has no index ix_content_sources_content_publisher_id, which EF assumes for a foreign key",
        "scfd.content_source_categories has no index ix_content_source_categories_content_source_id, which EF assumes for a foreign key",
        // No relationship is mapped, so EF does not order these writes by them: a new tenant and its key take two saves.
        "fk_schedules_pipeline on scfd.schedules is not in the model",
        "fk_api_keys_tenant on scfd.api_keys is not in the model",
        "fk_api_keys_rotated_from on scfd.api_keys is not in the model",
    ];

    [Fact]
    public async Task EfModel_ShouldDifferFromTheCatalogOnlyAsAccepted_AfterTheLastMigration()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("ef_catalog");
        var collection = new ServiceCollection().AddLogging();
        collection.AddScfd().Configure(options => options.ConnectionString = database);
        collection.AddScfdContentSourceCategories<SampleExternalType>(new ContentSourceKey("sample_source"));
        await using var services = collection.BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        var model = scope.ServiceProvider.GetRequiredService<ScfdDbContext>().GetService<IDesignTimeModel>().Model;
        var tables = model.GetRelationalModel().Tables.ToList();
        var names = tables.Select(table => $"{table.Schema}.{table.Name}").ToArray();
        var columns = await ColumnsAsync(database, names);
        var keys = await KeysAsync(database, names);
        var indexes = await IndexesAsync(database, names);

        var differences = tables.SelectMany(table => Columns(table, columns)
            .Concat(PrimaryKey(table, keys))
            .Concat(ForeignKeys(table, keys))
            .Concat(Indexes(table, indexes))).ToList();
        differences.AddRange(keys.Where(key => key.Type == 'f' && names.Contains(key.Target)
                && !tables.SelectMany(table => table.ForeignKeyConstraints).Any(mapped => mapped.Name == key.Name))
            .Select(key => $"{key.Name} on {key.Table} is not in the model"));

        columns.Select(column => column.Table).Distinct().Should().BeEquivalentTo(names, "each mapped table stands");
        keys.Should().Contain(key => key.Name == ContentSourceEntityConfiguration.AddressConstraint && key.Type == 'u',
            "the source repository reads a refused address by this name");
        differences.Except(Accepted).Should().BeEmpty("a mapping and the store agree on every column, type, key and index");
        Accepted.Except(differences).Should().BeEmpty("a difference that is gone leaves the accepted list");
    }

    /// <summary>Compares each mapped column, and lists the store's required columns the model leaves out.</summary>
    private static IEnumerable<string> Columns(ITable table, List<StoredColumn> catalog)
    {
        var name = $"{table.Schema}.{table.Name}";
        var stored = catalog.Where(column => column.Table == name).ToDictionary(column => column.Name);

        foreach (var column in table.Columns)
        {
            // A column of a derived type alone is nullable to EF, so the property says whether a value is required.
            bool isRequired = column.PropertyMappings.All(mapping => !mapping.Property.IsNullable);

            if (!stored.TryGetValue(column.Name, out var found))
                yield return $"{name}.{column.Name} is not in the store";
            else if (column.StoreType != found.Type)
                yield return $"{name}.{column.Name} is {column.StoreType} in the model and {found.Type} in the store";
            else if (isRequired != found.IsRequired)
                yield return $"{name}.{column.Name} is {(isRequired ? "required" : "nullable")} in the model and not in the store";
        }

        foreach (var column in stored.Values.Where(column => column.IsRequired && !column.HasDefault && table.FindColumn(column.Name) is null))
            yield return $"{name}.{column.Name} is required by the store and the model does not map it";
    }

    private static IEnumerable<string> PrimaryKey(ITable table, List<StoredKey> catalog)
    {
        var name = $"{table.Schema}.{table.Name}";
        var mapped = table.PrimaryKey!;
        var stored = catalog.Single(key => key.Table == name && key.Type == 'p');
        var columns = string.Join(", ", mapped.Columns.Select(column => column.Name));

        if (mapped.Name != stored.Name || columns != stored.Columns)
            yield return $"{name} has the primary key {mapped.Name} ({columns}) in the model and {stored.Name} ({stored.Columns}) in the store";
    }

    private static IEnumerable<string> ForeignKeys(ITable table, List<StoredKey> catalog)
    {
        var name = $"{table.Schema}.{table.Name}";

        foreach (var mapped in table.ForeignKeyConstraints)
        {
            if (catalog.SingleOrDefault(key => key.Table == name && key.Type == 'f' && key.Name == mapped.Name) is not { } stored)
            {
                yield return $"{name} has no foreign key {mapped.Name}";
                continue;
            }

            var columns = string.Join(", ", mapped.Columns.Select(column => column.Name));
            var target = $"{mapped.PrincipalTable.Schema}.{mapped.PrincipalTable.Name}";
            // Restrict and no action both refuse the delete.
            bool isCascading = mapped.OnDeleteAction == ReferentialAction.Cascade;

            if (columns != stored.Columns)
                yield return $"{mapped.Name} joins ({columns}) in the model and ({stored.Columns}) in the store";
            if (target != stored.Target)
                yield return $"{mapped.Name} points at {target} in the model and {stored.Target} in the store";
            if (isCascading != (stored.DeleteRule == 'c') || stored.DeleteRule is 'n' or 'd')
                yield return $"{mapped.Name} deletes by {mapped.OnDeleteAction} in the model and '{stored.DeleteRule}' in the store";
        }
    }

    private static IEnumerable<string> Indexes(ITable table, List<StoredIndex> catalog)
    {
        var name = $"{table.Schema}.{table.Name}";

        foreach (var mapped in table.Indexes)
        {
            var columns = string.Join(", ", mapped.Columns.Select(column => column.Name));
            var stored = catalog.SingleOrDefault(index => index.Table == name && index.Name == mapped.Name);
            bool isAssumed = mapped.MappedIndexes.All(index => ((IConventionIndex)index).GetConfigurationSource() == ConfigurationSource.Convention);

            if (stored is null)
                yield return $"{name} has no index {mapped.Name}" + (isAssumed ? ", which EF assumes for a foreign key" : "");
            else if (columns != stored.Columns || mapped.IsUnique != stored.IsUnique)
                yield return $"{mapped.Name} covers ({columns}){(mapped.IsUnique ? " uniquely" : "")} in the model and " +
                    $"({stored.Columns}){(stored.IsUnique ? " uniquely" : "")} in the store";
        }
    }

    private static Task<List<StoredColumn>> ColumnsAsync(string database, string[] tables)
    {
        return ReadAsync(database, tables,
            """
            SELECT n.nspname || '.' || c.relname, a.attname, format_type(a.atttypid, a.atttypmod), a.attnotnull,
                a.atthasdef OR a.attidentity <> ''
            FROM pg_attribute a JOIN pg_class c ON c.oid = a.attrelid JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname || '.' || c.relname = ANY(@tables) AND a.attnum > 0 AND NOT a.attisdropped
            """,
            row => new StoredColumn(row.GetString(0), row.GetString(1), row.GetString(2), row.GetBoolean(3), row.GetBoolean(4)));
    }

    private static Task<List<StoredKey>> KeysAsync(string database, string[] tables)
    {
        return ReadAsync(database, tables,
            """
            SELECT n.nspname || '.' || c.relname, k.conname, k.contype,
                (SELECT string_agg(a.attname, ', ' ORDER BY u.position) FROM unnest(k.conkey) WITH ORDINALITY u(number, position)
                    JOIN pg_attribute a ON a.attrelid = k.conrelid AND a.attnum = u.number),
                coalesce((SELECT tn.nspname || '.' || t.relname FROM pg_class t JOIN pg_namespace tn ON tn.oid = t.relnamespace
                    WHERE t.oid = k.confrelid), ''),
                k.confdeltype
            FROM pg_constraint k JOIN pg_class c ON c.oid = k.conrelid JOIN pg_namespace n ON n.oid = c.relnamespace
            WHERE n.nspname || '.' || c.relname = ANY(@tables) AND k.contype IN ('p', 'u', 'f')
            """,
            row => new StoredKey(row.GetString(0), row.GetString(1), row.GetChar(2), row.GetString(3), row.GetString(4), row.GetChar(5)));
    }

    private static Task<List<StoredIndex>> IndexesAsync(string database, string[] tables)
    {
        return ReadAsync(database, tables,
            """
            SELECT n.nspname || '.' || t.relname, c.relname,
                (SELECT string_agg(pg_get_indexdef(i.indexrelid, k, true), ', ' ORDER BY k) FROM generate_series(1, i.indnkeyatts) k),
                i.indisunique
            FROM pg_index i JOIN pg_class c ON c.oid = i.indexrelid JOIN pg_class t ON t.oid = i.indrelid
            JOIN pg_namespace n ON n.oid = t.relnamespace
            WHERE n.nspname || '.' || t.relname = ANY(@tables)
            """,
            row => new StoredIndex(row.GetString(0), row.GetString(1), row.GetString(2), row.GetBoolean(3)));
    }

    private static async Task<List<T>> ReadAsync<T>(
        string database,
        string[] tables,
        string sql,
        Func<NpgsqlDataReader, T> read)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("tables", tables);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<T>();

        while (await reader.ReadAsync())
            rows.Add(read(reader));

        return rows;
    }

    private sealed record StoredColumn(
        string Table,
        string Name,
        string Type,
        bool IsRequired,
        bool HasDefault);

    private sealed record StoredKey(
        string Table,
        string Name,
        char Type,
        string Columns,
        string Target,
        char DeleteRule);

    private sealed record StoredIndex(
        string Table,
        string Name,
        string Columns,
        bool IsUnique);

    /// <summary>Provides an external category, so the model maps the category hierarchy.</summary>
    private enum SampleExternalType
    {
        Flats = 1,
    }
}
