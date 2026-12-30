using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Holds the SQL that finds subjects by name over <c>scfd.subject_names</c>, which the store fills.</summary>
/// <remarks>Described in <c>packages/Module/Subjects/subjects.md</c> § Finding a subject by name.</remarks>
internal static class PostgresSubjectNameRepository
{
    /// <summary>Holds the lowest score a subject search returns.</summary>
    internal const double SearchFloor = 0.35;

    /// <summary>Holds the score a search tries first: a page full of such names needs no lower one.</summary>
    internal const double CloseFloor = 0.6;

    /// <summary>Reads each name key similar to one of <c>@keys</c>, with its subject and score.</summary>
    internal const string KeyMatchesSql = """
        SELECT n.subject_id,similarity(n.name,k) AS score
        FROM unnest(CAST(@keys AS text[])) k JOIN scfd.subject_names n ON n.is_key AND n.name % k
        """;

    /// <summary>Reads each subject a search for <c>@keys</c> or <c>@text</c> finds, with its best score.</summary>
    internal const string SearchMatchesSql = """
        SELECT subject_id,max(score) AS score FROM (
            -- Subjects share names, so each name is scored once; %> comes first since it alone keeps most of them.
            SELECT unnest(named.ids) AS subject_id,named.score FROM (
                SELECT array_agg(n.subject_id) AS ids,GREATEST(similarity(n.name,k),word_similarity(k,n.name)) AS score
                FROM unnest(CAST(@keys AS text[])) k JOIN scfd.subject_names n ON n.is_key AND (n.name %> k OR n.name % k)
                GROUP BY n.name,k) named
            UNION ALL
            SELECT n.subject_id,similarity(n.name,t)
            FROM unnest(ARRAY[lower(CAST(@text AS text))]) t JOIN scfd.subject_names n ON NOT n.is_key AND n.name % t) found
        GROUP BY subject_id
        """;

    /// <summary>Sets the similarity the two statements ask of a name, until the transaction ends.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The transaction the statements run in.</param>
    /// <param name="floor">The lowest similarity that counts as a match.</param>
    /// <param name="ct">The token that cancels the statement.</param>
    internal static Task<int> SetFloorAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        double floor,
        CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            SELECT set_config('pg_trgm.similarity_threshold',CAST(CAST(@floor AS float8) AS text),true),
                   set_config('pg_trgm.word_similarity_threshold',CAST(CAST(@floor AS float8) AS text),true)
            """, ct, ("floor", floor));
}
