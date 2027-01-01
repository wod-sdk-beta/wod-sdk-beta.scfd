using Npgsql;
using Scfd.Tests.Integration.Posts;

namespace Scfd.Tests.Integration.Delivery;

/// <summary>Copies one stored post many times in SQL, for a case that needs thousands of them.</summary>
internal static class StoredPostCloner
{
    /// <summary>Adds copies of a post with a link each and, for a subscription, copies of its events of the post.</summary>
    /// <param name="host">The host whose database holds the post.</param>
    /// <param name="postId">The post to copy.</param>
    /// <param name="count">How many copies to add.</param>
    /// <param name="holderId">The subscription whose log then holds the copies too, or null for none.</param>
    internal static async Task CloneAsync(
        PostHost host,
        Guid postId,
        int count,
        Guid? holderId)
    {
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        string posts = await ColumnsAsync(connection, "posts", "id");
        string links = await ColumnsAsync(connection, "post_links", "id", "post_id", "external_key", "url", "url_key");
        string events = await ColumnsAsync(connection, "subscription_event", "id", "event_id", "post_id", "post_key", "item_id", "tx");
        await using var insert = new NpgsqlCommand($"""
            CREATE TEMP TABLE clone AS SELECT gen_random_uuid() AS id FROM generate_series(1,{count});
            INSERT INTO scfd.posts(id,{posts}) SELECT clone.id,{Of("p", posts)} FROM clone CROSS JOIN scfd.posts p WHERE p.id=@post;
            INSERT INTO scfd.post_links(id,post_id,external_key,url,url_key,{links})
                SELECT gen_random_uuid(),clone.id,md5(clone.id::text),'https://mstar.uz/' || clone.id,decode(md5(clone.id::text),'hex'),{Of("l", links)}
                FROM clone CROSS JOIN scfd.post_links l WHERE l.post_id=@post;
            INSERT INTO scfd.subscription_event(event_id,post_id,post_key,item_id,{events})
                SELECT gen_random_uuid(),clone.id,replace(clone.id::text,'-',''),md5(clone.id::text),{Of("e", events)}
                FROM clone CROSS JOIN scfd.subscription_event e WHERE e.post_id=@post AND e.subscription_id=@holder;
            DROP TABLE clone;
            ANALYZE scfd.posts; ANALYZE scfd.post_links; ANALYZE scfd.subscription_event;
            """, connection) { CommandTimeout = 120 };
        insert.Parameters.AddWithValue("post", postId);
        insert.Parameters.AddWithValue("holder", holderId ?? Guid.Empty);
        await insert.ExecuteNonQueryAsync();
    }

    private static string Of(string alias, string columns)
    {
        return string.Join(",", columns.Split(',').Select(column => $"{alias}.{column}"));
    }

    private static async Task<string> ColumnsAsync(
        NpgsqlConnection connection,
        string table,
        params string[] except)
    {
        await using var command = new NpgsqlCommand("""
            SELECT string_agg(quote_ident(column_name),',' ORDER BY ordinal_position) FROM information_schema.columns
            WHERE table_schema='scfd' AND table_name=@table AND is_generated='NEVER' AND is_identity='NO' AND column_name<>ALL(@except)
            """, connection);
        command.Parameters.AddWithValue("table", table);
        command.Parameters.AddWithValue("except", except);

        return (string)(await command.ExecuteScalarAsync())!;
    }
}
