using Npgsql;

namespace Scfd.Tests.Migrations;

/// <summary>Represents one line of a schema dump and the object it belongs to.</summary>
/// <param name="Object">The object's kind and name, such as <c>table scfd.posts</c>.</param>
/// <param name="Line">The line as the dump shows it; a member of the object is indented.</param>
internal sealed record SchemaLine(string Object, string Line)
{
    /// <summary>Gets the line with its object, so it reads alone.</summary>
    public string Alone => Line.StartsWith(' ') ? $"{Object}: {Line.TrimStart()}" : Line;
}

/// <summary>Reads a database's schema as text that two runs of the same migrations spell alike.</summary>
internal static class SchemaDump
{
    // Partitions follow the month of the run and the migration history follows the SDK, so neither is read; columns sort by
    // name, so a column that a rollback drops and adds again reads the same.
    private const string Sql =
        """
        WITH space AS (
            SELECT oid, nspname FROM pg_namespace WHERE nspname NOT LIKE 'pg\_%' AND nspname <> 'information_schema'
        ), own AS (
            SELECT objid FROM pg_depend WHERE deptype = 'e'
        ), relation AS (
            SELECT c.oid, c.relkind, c.reloptions, n.nspname || '.' || c.relname AS name,
                   CASE c.relkind WHEN 'v' THEN 'view ' WHEN 'm' THEN 'view ' WHEN 'S' THEN 'sequence ' ELSE 'table ' END || n.nspname || '.' || c.relname AS object
            FROM pg_class c JOIN space n ON n.oid = c.relnamespace
            WHERE c.relkind IN ('r', 'p', 'v', 'm', 'S', 'f') AND NOT c.relispartition AND c.relname NOT LIKE '%\_migration\_history%'
              AND c.oid NOT IN (SELECT objid FROM own)
        ), routine AS (
            SELECT p.oid, 'function ' || n.nspname || '.' || p.proname || '(' || pg_get_function_identity_arguments(p.oid) || ')' AS object
            FROM pg_proc p JOIN space n ON n.oid = p.pronamespace
            WHERE p.prokind IN ('f', 'p') AND p.proname NOT LIKE '%migration\_history%' AND p.oid NOT IN (SELECT objid FROM own)
        ), part (object, rank, key, line) AS (
            SELECT 'extension ' || e.extname, 0, '', 'extension ' || e.extname || ' in ' || n.nspname
            FROM pg_extension e JOIN space n ON n.oid = e.extnamespace
            UNION ALL SELECT 'schema ' || nspname, 0, '', 'schema ' || nspname FROM space
            UNION ALL
            SELECT 'enum ' || n.nspname || '.' || t.typname, 0, '',
                   'enum ' || n.nspname || '.' || t.typname || ': ' || string_agg(e.enumlabel, ', ' ORDER BY e.enumsortorder)
            FROM pg_type t JOIN space n ON n.oid = t.typnamespace JOIN pg_enum e ON e.enumtypid = t.oid
            GROUP BY n.nspname, t.typname
            UNION ALL
            SELECT r.object, 0, '', r.object || coalesce(' partitioned by ' || pg_get_partkeydef(r.oid), '')
                   || coalesce(' with (' || array_to_string(r.reloptions, ', ') || ')', '')
                   || CASE WHEN r.relkind IN ('v', 'm') THEN ' as ' || pg_get_viewdef(r.oid) ELSE '' END
            FROM relation r
            UNION ALL
            SELECT r.object, 1, a.attname, '  column ' || a.attname || ' ' || format_type(a.atttypid, a.atttypmod)
                   || CASE WHEN a.attnotnull THEN ' not null' ELSE '' END
                   || CASE a.attidentity WHEN 'a' THEN ' identity always' WHEN 'd' THEN ' identity by default' ELSE '' END
                   || coalesce(CASE WHEN a.attgenerated = '' THEN ' default ' ELSE ' generated as ' END || pg_get_expr(d.adbin, d.adrelid), '')
                   || coalesce(' collate ' || o.collname, '')
            FROM relation r
            JOIN pg_attribute a ON a.attrelid = r.oid AND a.attnum > 0 AND NOT a.attisdropped AND r.relkind <> 'S'
            JOIN pg_type t ON t.oid = a.atttypid
            LEFT JOIN pg_attrdef d ON d.adrelid = a.attrelid AND d.adnum = a.attnum
            LEFT JOIN pg_collation o ON o.oid = a.attcollation AND a.attcollation <> t.typcollation
            UNION ALL
            SELECT r.object, 2, c.relname, '  partition ' || c.relname || ' default'
            FROM relation r JOIN pg_inherits i ON i.inhparent = r.oid JOIN pg_class c ON c.oid = i.inhrelid
            WHERE pg_get_expr(c.relpartbound, c.oid) = 'DEFAULT' AND c.relkind IN ('r', 'p')
            UNION ALL
            SELECT r.object, 3, k.conname, '  constraint ' || k.conname || ' ' || pg_get_constraintdef(k.oid)
            FROM relation r JOIN pg_constraint k ON k.conrelid = r.oid AND k.contype <> 'n'
            UNION ALL
            SELECT r.object, 4, c.relname, '  index ' || pg_get_indexdef(i.indexrelid) || CASE WHEN i.indisvalid THEN '' ELSE ' INVALID' END
            FROM relation r JOIN pg_index i ON i.indrelid = r.oid JOIN pg_class c ON c.oid = i.indexrelid
            WHERE NOT EXISTS (SELECT 1 FROM pg_constraint k WHERE k.conindid = i.indexrelid AND k.contype IN ('p', 'u', 'x'))
            UNION ALL
            SELECT r.object, 5, t.tgname, '  trigger ' || pg_get_triggerdef(t.oid)
            FROM relation r JOIN pg_trigger t ON t.tgrelid = r.oid AND NOT t.tgisinternal
            UNION ALL
            SELECT f.object, 0, '', f.object FROM routine f
            UNION ALL
            SELECT f.object, 1, lpad(body.number::text, 5, '0'), '  ' || body.text
            FROM routine f, unnest(string_to_array(rtrim(pg_get_functiondef(f.oid), E'\n'), E'\n')) WITH ORDINALITY AS body(text, number)
        )
        SELECT object, line FROM part ORDER BY object COLLATE "C", rank, key COLLATE "C"
        """;

    /// <summary>Reads the schema, ordered by object.</summary>
    /// <param name="connectionString">The database to read.</param>
    public static async Task<List<SchemaLine>> ReadAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(Sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var lines = new List<SchemaLine>();

        while (await reader.ReadAsync())
        {
            var parts = reader.GetString(1).ReplaceLineEndings("\n").Split('\n');
            // A definition PostgreSQL prints over several lines keeps its later ones indented under the first.
            lines.AddRange(parts.Select((part, at) => new SchemaLine(reader.GetString(0), (at == 0 ? part : "    " + part.TrimStart()).TrimEnd())));
        }

        return lines;
    }

    /// <summary>Lists what differs between two dumps, each line with its object, the lost ones first.</summary>
    /// <param name="before">The dump that was expected.</param>
    /// <param name="after">The dump that was read.</param>
    public static IEnumerable<string> Differences(IEnumerable<SchemaLine> before, IEnumerable<SchemaLine> after)
    {
        var expected = before.Select(line => line.Alone).ToList();
        var actual = after.Select(line => line.Alone).ToList();

        return expected.Except(actual, StringComparer.Ordinal).Select(line => "- " + line)
            .Concat(actual.Except(expected, StringComparer.Ordinal).Select(line => "+ " + line));
    }
}
