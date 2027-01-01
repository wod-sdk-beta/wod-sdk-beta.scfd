using System.Data.Common;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Store;

/// <summary>Checks that the database can hold SCFD and that its event feeds can show every stored row.</summary>
/// <remarks>Matching folds Cyrillic and Uzbek Latin into trigrams; a locale that skips them fails silently.</remarks>
internal static class StoreSelfTest
{
    /// <summary>Holds the Cyrillic probe whose trigrams must come back non-empty.</summary>
    public const string CyrillicProbe = "привет";

    /// <summary>Holds the oldest major version of PostgreSQL the store runs on.</summary>
    private const int MinServerMajor = 19;

    /// <summary>Holds the largest number <c>scfd.subject_events</c> stores, the last entry of its cursor index.</summary>
    private const string NewestSubjectEvent = "SELECT e.tx FROM scfd.subject_events e ORDER BY e.tx DESC LIMIT 1";

    /// <summary>Holds the same of <c>scfd.subscription_event</c>, whose cursor index leads with the subscription.</summary>
    private const string NewestSubscriptionEvent =
        "SELECT max(newest.tx) FROM scfd.subscriptions s CROSS JOIN LATERAL "
        + "(SELECT e.tx FROM scfd.subscription_event e WHERE e.subscription_id = s.id ORDER BY e.tx DESC LIMIT 1) newest";

    /// <summary>Reads the server version, the encoding and whether <c>pg_trgm</c> is on offer, before migrating.</summary>
    public static async Task<StoreProbe> ProbeBeforeMigrationAsync(DbConnection connection, CancellationToken cancellationToken)
    {
        var version = await ScalarAsync<int>(connection, "SELECT current_setting('server_version_num')::int", cancellationToken);
        var encoding = await ScalarAsync<string>(connection,
            "SELECT pg_encoding_to_char(encoding) FROM pg_database WHERE datname = current_database()", cancellationToken);
        var available = await ScalarAsync<bool>(connection,
            "SELECT EXISTS (SELECT 1 FROM pg_available_extensions WHERE name = 'pg_trgm')", cancellationToken);
        // The store's SQL and its migrations name pg_trgm's functions, operators and index classes unqualified.
        var offPath = await ScalarAsync<string>(connection,
            "SELECT quote_ident(n.nspname) FROM pg_extension e JOIN pg_namespace n ON n.oid = e.extnamespace "
            + "WHERE e.extname = 'pg_trgm' AND n.nspname <> ALL (current_schemas(true))", cancellationToken);

        return new StoreProbe(version, encoding ?? "unknown", available, TrigramCount: null) { TrigramSchemaOffPath = offPath };
    }

    /// <summary>Adds what only a migrated store answers: the Cyrillic trigrams and the event feeds' numbers.</summary>
    public static async Task<StoreProbe> ProbeAfterMigrationAsync(
        DbConnection connection,
        StoreProbe before,
        CancellationToken cancellationToken)
    {
        var count = await ScalarAsync<int>(connection,
            $"SELECT coalesce(array_length(show_trgm('{CyrillicProbe}'), 1), 0)", cancellationToken);
        var subjects = await ScalarAsync<long>(connection, CountAheadSql(NewestSubjectEvent), cancellationToken);
        var subscriptions = await ScalarAsync<long>(connection, CountAheadSql(NewestSubscriptionEvent), cancellationToken);

        return before with { TrigramCount = count, SubjectEventsAhead = subjects, SubscriptionEventsAhead = subscriptions };
    }

    /// <summary>Counts the ids from the snapshot's <c>xmax</c> through the number <paramref name="newest"/> reads.</summary>
    // Not xmin: an open transaction holds it back, and rows committed since are past it on a healthy store.
    private static string CountAheadSql(string newest)
    {
        return $"SELECT greatest(({newest})::text::numeric - pg_snapshot_xmax(pg_current_snapshot())::text::numeric + 1, 0)::bigint";
    }

    /// <summary>Lists what the probe shows is missing; empty when the database can hold SCFD.</summary>
    public static IReadOnlyList<string> Evaluate(StoreProbe probe)
    {
        var failures = new List<string>();
        if (probe.ServerVersion / 10_000 < MinServerMajor)
            failures.Add($"the server is PostgreSQL {probe.ServerVersion / 10_000}.{probe.ServerVersion % 10_000}, older than {MinServerMajor} — move the database to PostgreSQL {MinServerMajor} or newer");
        if (!string.Equals(probe.Encoding, "UTF8", StringComparison.OrdinalIgnoreCase))
            failures.Add($"the database encoding is {probe.Encoding}, not UTF8 — create it with ENCODING 'UTF8' and a UTF-8 locale");
        if (!probe.IsTrigramAvailable)
            failures.Add("the server does not offer the pg_trgm extension — install PostgreSQL's contrib modules");
        if (probe.TrigramSchemaOffPath is { } schema)
            failures.Add($"pg_trgm is installed in schema {schema}, which the search_path does not reach, and SCFD calls it unqualified — add {schema} to the search_path of SCFD's role or database and grant the role USAGE on it");
        if (probe.TrigramCount is 0)
            failures.Add($"show_trgm('{CyrillicProbe}') returned no trigrams — the database locale skips non-ASCII letters; use a UTF-8 locale such as en_US.utf8");

        var ahead = new List<string>();
        if (probe.SubjectEventsAhead > 0)
            ahead.Add($"scfd.subject_events is {probe.SubjectEventsAhead}");
        if (probe.SubscriptionEventsAhead > 0)
            ahead.Add($"scfd.subscription_event is {probe.SubscriptionEventsAhead}");
        if (ahead.Count > 0)
            failures.Add($"{string.Join(" and ", ahead)} transaction numbers ahead of this server's counter, as after a dump and restore, so the feeds hide events and saved cursors would skip new ones — move the counter past them with the repair in engineering/deployment/deployment.md § Local Compose");

        return failures;
    }

    /// <summary>Formats the failures as the message boot stops with.</summary>
    public static string Describe(IReadOnlyList<string> failures)
    {
        return "SCFD refuses to start on this database: " + string.Join("; ", failures) + ".";
    }

    private static async Task<T?> ScalarAsync<T>(
        DbConnection connection,
        string sql,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var value = await command.ExecuteScalarAsync(cancellationToken);

        return value is null or DBNull ? default : (T)Convert.ChangeType(value, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
    }
}
