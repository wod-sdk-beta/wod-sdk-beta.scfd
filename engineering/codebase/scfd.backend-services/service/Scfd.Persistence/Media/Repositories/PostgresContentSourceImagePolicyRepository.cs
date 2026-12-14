using Scfd.Application.Media.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Persistence.Media.Repositories;

/// <summary>Stores the instance policy for collected post images in SCFD's database.</summary>
public sealed class PostgresContentSourceImagePolicyRepository([FromKeyedServices(ScfdModuleConstants.ServiceKey)] NpgsqlDataSource database)
    : IContentSourceImagePolicyRepository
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
}
