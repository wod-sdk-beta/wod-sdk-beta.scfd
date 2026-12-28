using System.Security.Cryptography;
using Npgsql;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Logging;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.ContentPublishers;

namespace Scfd.Api.Sources.Upgrade;

/// <summary>Verifies existing publisher logos and fills missing references before migration 085.</summary>
internal static class PublisherLogoBackfill
{
    /// <summary>Prepares publisher logos on a database paused at migration 084.</summary>
    internal static async Task<int> RunAsync(IServiceProvider scopedServices, NpgsqlConnection connection,
        TextWriter output, TextWriter error, CancellationToken ct)
    {
        var stage = "reading publishers";
        try
        {
            var publishers = await ReadAsync(connection, null, ct);
            var missing = Plan(publishers);
            List<(Guid PublisherId, Guid FileId)> resolved = [];
            if (publishers.Count > 0)
            {
                stage = "connecting to Files";
                var clock = scopedServices.GetRequiredService<IUtcClock>();
                var files = scopedServices.GetService<IFileStoreBroker>()
                    ?? throw new UpgradeRefusal("The Files store is not configured.");
                foreach (var publisher in publishers)
                {
                    if (publisher.LogoId is not { } id)
                        continue;

                    stage = $"verifying the Files logo for {publisher.Key}";
                    await VerifyAsync(files, new FileId(id), null, clock, ct);
                }

                var uploads = missing.Count > 0 ? scopedServices.GetService<IFileUploadsBroker>() : null;
                foreach (var (id, key, logo) in missing)
                {
                    stage = $"uploading the Files logo for {key}";
                    if (uploads is null)
                        throw new UpgradeRefusal("Files uploads are not configured.");
                    var hash = Convert.ToHexStringLower(SHA256.HashData(logo.Content.Span));
                    using var stream = new MemoryStream(logo.Content.ToArray(), writable: false);
                    var upload = await uploads.UploadAsync(stream, new UploadSpec
                    {
                        Name = $"{key}.svg",
                        ContentType = logo.ContentType,
                        Visibility = FileVisibility.Public,
                        IdempotencyKey = $"eca:content-publisher-logo:{key}:{hash}",
                    }, ct);
                    if (upload is not Result<FileModel>.Success { Value: var file })
                        throw new UpgradeRefusal("Files declined the logo upload.");
                    if (!string.Equals(file.Sha256, hash, StringComparison.OrdinalIgnoreCase))
                        throw new UpgradeRefusal("The uploaded logo SHA-256 differs from the shipped asset.");

                    stage = $"verifying the Files logo for {key}";
                    await VerifyAsync(files, file.Id, hash, clock, ct);
                    resolved.Add((id, file.Id.Value));
                }
            }

            stage = "applying the publisher logo backfill";
            await ApplyAsync(connection, publishers, resolved, ct);
            await output.WriteLineAsync($"Verified {publishers.Count} publisher logos and filled {resolved.Count}.");
            return 0;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            ct.ThrowIfCancellationRequested();
            var reason = exception switch
            {
                UpgradeRefusal refusal => refusal.Message,
                PostgresException { SqlState: PostgresErrorCodes.LockNotAvailable } =>
                    "The publisher table is busy. Stop writers and run preparation again.",
                _ => ExceptionNames.NameOf(exception),
            };
            await error.WriteLineAsync($"Publisher logo preparation failed while {stage}. {reason}");
            return 1;
        }
    }

    private static List<(Guid Id, string Key, FileContentSpec Logo)> Plan(IReadOnlyList<Publisher> publishers)
    {
        var claimed = new HashSet<string>(StringComparer.Ordinal);
        List<(Guid, string, FileContentSpec)> missing = [];
        foreach (var publisher in publishers)
        {
            var key = publisher.Key switch
            {
                "birbir" => "birbir_uz",
                "hata" => "hata_uz",
                "joymee" => "joymee_uz",
                "olx" => OlxConstants.OrganizationKey,
                _ => publisher.Key,
            };
            if (key != publisher.Key && !publisher.Name.Equals(publisher.Key, StringComparison.OrdinalIgnoreCase))
                throw new UpgradeRefusal($"Legacy publisher {publisher.Key} does not match its expected name.");
            if (!claimed.Add(key))
                throw new UpgradeRefusal($"Multiple publishers claim the logo for {key}.");
            if (publisher.LogoId == Guid.Empty)
                throw new UpgradeRefusal($"Publisher {publisher.Key} has an empty logo ID.");
            if (publisher.LogoId.HasValue)
                continue;

            try
            {
                var asset = key switch
                {
                    OlxConstants.OrganizationKey => OlxContentPackage.Declaration.ContentPublishers.Single().Logo,
                    AfishaContentPackage.OrganizationKey =>
                        AfishaContentPackage.Declaration.ContentPublishers.Single().Logo,
                    _ => ContentPublisherLogoResources.Load(key),
                };
                if (asset.Content.IsEmpty)
                    throw new UpgradeRefusal($"The shipped logo for {key} is empty.");
                missing.Add((publisher.Id, key, asset));
            }
            catch (InvalidOperationException)
            {
                throw new UpgradeRefusal($"No unique shipped logo was found for publisher {key}.");
            }
        }

        return missing;
    }

    private static async Task VerifyAsync(IFileStoreBroker files, FileId id, string? expectedHash, IUtcClock clock,
        CancellationToken ct)
    {
        if (id.Value == Guid.Empty)
            throw new UpgradeRefusal("Files returned an empty logo ID.");
        if (await files.GetAsync(id, ct) is not Result<FileModel>.Success { Value: var file })
            throw new UpgradeRefusal("The logo is missing or inaccessible in Files.");
        if (file.Id != id || file.Visibility != FileVisibility.Public || file.State != FileState.Ready
            || file.DeletedAtUtc.HasValue || file.ExpiresAtUtc <= clock.UtcNow || file.Size <= 0
            || !file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            throw new UpgradeRefusal("The logo must be a ready, public image in Files.");
        if (await files.OpenReadAsync(id, cancellationToken: ct) is not Result<FileContent>.Success { Value: var read })
            throw new UpgradeRefusal("Files could not open the logo for reading.");

        await using var stream = read.Content;
        var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, ct));
        if (read.Range is not null || read.Length != file.Size
            || !string.Equals(file.Sha256, hash, StringComparison.OrdinalIgnoreCase)
            || expectedHash is not null && !string.Equals(expectedHash, hash, StringComparison.OrdinalIgnoreCase))
            throw new UpgradeRefusal("The logo length or SHA-256 does not match the file in Files.");
    }

    private static async Task<List<Publisher>> ReadAsync(NpgsqlConnection connection, NpgsqlTransaction? transaction,
        CancellationToken ct)
    {
        const string sql = "SELECT id, key, name, logo_file_id, xmin::text FROM scfd.post_publishers ORDER BY id";
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        await using var reader = await command.ExecuteReaderAsync(ct);
        List<Publisher> rows = [];
        while (await reader.ReadAsync(ct))
            rows.Add(new Publisher(reader.GetGuid(0), reader.GetString(1), reader.GetString(2),
                reader.IsDBNull(3) ? null : reader.GetGuid(3), reader.GetString(4)));

        return rows;
    }

    private static async Task ApplyAsync(NpgsqlConnection connection, IReadOnlyList<Publisher> original,
        IReadOnlyList<(Guid PublisherId, Guid FileId)> resolved, CancellationToken ct)
    {
        await using var transaction = await connection.BeginTransactionAsync(ct);
        const string lockSql = "LOCK TABLE scfd.post_publishers IN EXCLUSIVE MODE NOWAIT";
        await using (var command = new NpgsqlCommand(lockSql, connection, transaction))
            await command.ExecuteNonQueryAsync(ct);
        if (!original.SequenceEqual(await ReadAsync(connection, transaction, ct)))
            throw new UpgradeRefusal("Publishers changed during preparation. Stop writers and run preparation again.");

        if (resolved.Count > 0)
        {
            const string sql = """
                UPDATE scfd.post_publishers AS p
                SET logo_file_id = fill.logo_id, updated_at = now()
                FROM unnest(@ids, @logos) AS fill(id, logo_id)
                WHERE p.id = fill.id AND p.logo_file_id IS NULL
                """;
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("ids", resolved.Select(row => row.PublisherId).ToArray());
            command.Parameters.AddWithValue("logos", resolved.Select(row => row.FileId).ToArray());
            if (await command.ExecuteNonQueryAsync(ct) != resolved.Count)
                throw new UpgradeRefusal("The database did not fill every missing logo reference.");
        }

        await transaction.CommitAsync(ct);
    }

    private sealed record Publisher(Guid Id, string Key, string Name, Guid? LogoId, string Version);
}
