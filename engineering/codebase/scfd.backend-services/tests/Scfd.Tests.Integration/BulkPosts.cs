using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Integration;

/// <summary>Writes posts in bulk, each with a document too large for its own row, as a collected page leaves.</summary>
internal static class BulkPosts
{
    /// <summary>How many posts <see cref="InsertAsync"/> writes.</summary>
    internal const int Count = 20_000;

    /// <summary>How many of them were posted in 2019; the others name the day they were first seen, in 2026.</summary>
    internal const int Of2019 = Count / 1000;

    /// <summary>Opens each post's document once: the least a read of every document can cost.</summary>
    internal const string OpenOnceSql = "SELECT count(base->>'title') FROM scfd.posts";

    /// <summary>Writes the posts, numbered from 1 in the last group of their ids.</summary>
    internal static Task<int> InsertAsync(NpgsqlConnection connection)
    {
        return connection.ExecuteAsync(null, """
            INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base)
            SELECT CAST('00000000-0000-7000-8000-' || lpad(n::text,12,'0') AS uuid),'event',seen.at,seen.at,seen.at,jsonb_build_object(
                'title','Post ' || n,'language',jsonb_build_object('code',CASE WHEN n%4=0 THEN 'uz' ELSE 'ru' END),
                'postedAt',jsonb_build_object('value',CASE WHEN n%1000=0 THEN '2019-05-01' ELSE to_char(seen.at,'YYYY-MM-DD') END),
                'extras',jsonb_build_object('page',(SELECT string_agg(md5(n || '-' || line),'') FROM generate_series(1,100) line)))
            FROM generate_series(1,@count) n, LATERAL (SELECT timestamptz '2026-11-01 00:00+00' - n*interval '10 minutes' AS at) seen
            """, CancellationToken.None, ("count", Count));
    }
}
