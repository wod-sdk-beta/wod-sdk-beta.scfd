using Npgsql;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Clears the bodies of captures past their expiry; the row, its hashes and its size stay.</summary>
internal static class CaptureScrub
{
    /// <summary>Holds the reason a capture scrubbed for its age records.</summary>
    internal const string Expired = "expired";

    // A row another host holds is skipped, and a scrubbed row no longer matches, so hosts and repeats never overlap.
    // The two IS tests are the predicate of ix_captures_body_expiry (064), so a batch never reads a bodyless capture.
    private const string Sql = """
        WITH due AS (
            SELECT captured_at, id FROM scfd.captures
            WHERE expires_at <= @now AND scrubbed_at IS NULL AND body_inline IS NOT NULL
            ORDER BY expires_at
            LIMIT @batch
            FOR UPDATE SKIP LOCKED
        )
        UPDATE scfd.captures capture
        SET body_inline = NULL, scrubbed_at = @now, scrub_reason = @reason
        FROM due
        WHERE capture.captured_at = due.captured_at AND capture.id = due.id
        """;

    /// <summary>Scrubs one batch of expired captures, the longest expired first.</summary>
    /// <param name="dataSource">The module's store.</param>
    /// <param name="now">The time an expiry is compared with, and the scrub time recorded.</param>
    /// <param name="batch">The most captures to scrub.</param>
    /// <param name="cancellationToken">Cancels the statement.</param>
    /// <returns>The number of captures scrubbed.</returns>
    internal static async Task<int> RunAsync(NpgsqlDataSource dataSource, DateTimeOffset now, int batch,
        CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand(Sql);
        command.Parameters.AddWithValue("now", now.ToUniversalTime());
        command.Parameters.AddWithValue("batch", batch);
        command.Parameters.AddWithValue("reason", Expired);

        return await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
