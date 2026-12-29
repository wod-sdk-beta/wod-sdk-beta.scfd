using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Media;

/// <summary>Stores the instance policy for collected post images in SCFD's database.</summary>
internal sealed class PostgresContentSourceImagePolicyRepository(
    [FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database,
    IUtcClock clock) : IContentSourceImagePolicyRepository
{
    /// <inheritdoc />
    public async Task<string[]> ReadAsync(CancellationToken ct)
    {
        await using var command = database.CreateCommand("SELECT post_presets FROM scfd.source_image_policy WHERE is_singleton");

        return (string[])(await command.ExecuteScalarAsync(ct))!;
    }

    /// <inheritdoc />
    public async Task<string[]> SaveAsync(string[] presets, CancellationToken ct)
    {
        await using var command = database.CreateCommand("""
            UPDATE scfd.source_image_policy SET post_presets = @presets WHERE is_singleton RETURNING post_presets
            """);
        command.Parameters.AddWithValue("presets", presets);

        return (string[])(await command.ExecuteScalarAsync(ct))!;
    }

    /// <inheritdoc />
    public async Task EnsureCutoffAsync(CancellationToken ct)
    {
        // Only a store that began empty has no cutoff, so a post stored before this call still gets its images.
        await using var command = database.CreateCommand("""
            UPDATE scfd.source_image_policy SET collect_after = LEAST(@now, (SELECT min(first_seen_at) FROM scfd.post_links))
            WHERE is_singleton AND collect_after IS NULL
            """);
        command.Parameters.AddWithValue("now", clock.UtcNow);
        await command.ExecuteNonQueryAsync(ct);
    }
}
