using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

/// <summary>Represents one post-tags answer to store: a done answer carries its validated tags.</summary>
internal sealed record PostTagsRecord(
    Guid PostId,
    byte[] ContentHash,
    int Revision,
    ExtractionStatus Status,
    string? Error,
    int? PromptVersion,
    string? PromptHash,
    Guid? InferenceId,
    string? Model,
    ValidatedPostTags? Tags,
    DateTimeOffset? RetryAtUtc,
    PostWorkClaim? Claim)
{
    /// <summary>Gets whether an operator asked for the answer: a direct call, or a row that names the post.</summary>
    internal bool IsExplicit => Claim is null or { IsExplicit: true };
}

/// <summary>Represents what storing an answer did to the post.</summary>
internal sealed record PostTagsWriteResult(bool IsStored, int? NewRevision);

internal sealed partial class ModulePostBroker
{
    /// <summary>Stores a post-tags answer and resolves the post again when it is done and current.</summary>
    /// <remarks>A failed or unavailable answer never replaces a done one.</remarks>
    internal async Task<PostTagsWriteResult> WriteTagsAsync(PostTagsRecord record, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await connection.LockPostsAsync(transaction, ct);
        var post = await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, record.PostId, ct);

        if (post is null)
        {
            await transaction.CommitAsync(ct);

            return new(false, null);
        }

        var now = clock.UtcNow;
        bool done = record.Status == ExtractionStatus.Done && record.Tags is not null;
        string? before = done && record.Claim?.RunId is not null
            ? await PostgresPostTagsRepository.ReadExtractionInputsAsync(connection, transaction, record.PostId, record.ContentHash, ct) : null;
        var former = done ? await PostgresPostExtractionRepository.ReadTagsAsync(connection, transaction, record.PostId, record.ContentHash, ct) : null;
        await PostgresPostTagsRepository.UpsertAnswerAsync(connection, transaction, record, done, now, ct);

        int? revised = null;
        bool current = post.MergedInto is null && PostTagsContent.Hash(post.Base).AsSpan().SequenceEqual(record.ContentHash);
        if (done && current && await ResolveAsync(connection, transaction, record.PostId, now, true, ct, onlyIfChanged: true) is { } status)
        {
            var updated = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, record.PostId, ct))!;
            await DeliveryEventWriter.AppendAsync(connection, transaction, updated, status, DeliveryEventType.PostChanged, null, null, now, _postFilters, [], ct);
            revised = updated.Revision;
        }
        if (done && current && record.Claim?.RunId is { } runId)
            await QueueRerunExtractionAsync(connection, transaction, record, runId,
                before != await PostgresPostTagsRepository.ReadExtractionInputsAsync(connection, transaction, record.PostId, record.ContentHash, ct), now, ct);
        else if (done && current)
            await QueueExtractionAsync(connection, transaction, record.PostId, record.ContentHash, now, record.IsExplicit, isRepriced: false, ct);
        if (current && former is not null)
            await QueueReturnAsync(connection, transaction, record, former, now, ct);
        await (record.Claim is { } claim
            ? PostgresPostWorkRepository.SettleAsync(connection, transaction, claim, record.RetryAtUtc, record.Error, ct)
            : PostgresPostWorkRepository.SettleUnclaimedAsync(connection, transaction, record.PostId, PostTagsConstants.WorkKind, record.ContentHash,
                now, record.RetryAtUtc, record.Error, ct));
        await transaction.CommitAsync(ct);

        return new(true, revised);
    }

    /// <summary>Writes the tags a post's source sections imply, in code, when its text has no done answer.</summary>
    /// <remarks>Applies only when every link supplying its title and text sits in a tag-declaring section.</remarks>
    private async Task<StoredPostTags?> WriteImpliedTagsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        WoD.Sdk.Beta.Be.Scfd.Extraction.PostEnvelope resolved,
        IReadOnlyDictionary<string, Guid> provenance,
        byte[] contentHash,
        int bump,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (!tagging.IsEnabled || !PostTagsContent.HasContent(resolved)
            || await PostgresPostTagsRepository.HasDoneAnswerAsync(connection, transaction, postId, contentHash, ct))
            return null;

        var links = new[] { "title", "text" }.Where(provenance.ContainsKey).Select(field => provenance[field]).Distinct().ToArray();

        if (await implied.ResolveAsync(connection, transaction, links, ct) is not { } tags)
            return null;

        var stored = tags.ToStored();
        await PostgresPostTagsRepository.UpsertImpliedAsync(connection, transaction, postId, contentHash, bump, tags.SubjectType, stored, now, ct);

        return stored;
    }

    /// <summary>Gives a post whose sections imply tags those tags now, for a worker that claimed its row.</summary>
    /// <returns>Whether the post's current title and text now have tags a rule wrote.</returns>
    internal async Task<bool> ApplyImpliedTagsAsync(Guid postId, CancellationToken ct)
    {
        if (!tagging.IsEnabled)
            return false;

        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await connection.LockPostsAsync(transaction, ct);
        var post = await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, postId, ct);
        var links = post is null ? [] : new[] { "title", "text" }.Where(post.FieldSources.ContainsKey).Select(field => post.FieldSources[field]).Distinct().ToArray();

        if (post is not { MergedInto: null } || !PostTagsContent.HasContent(post.Base)
            || await implied.ResolveAsync(connection, transaction, links, ct) is null)
        {
            await transaction.CommitAsync(ct);

            return false;
        }

        var now = clock.UtcNow;
        if (await ResolveAsync(connection, transaction, postId, now, true, ct, onlyIfChanged: true) is { } before)
            await DeliveryEventWriter.AppendAsync(connection, transaction,
                (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, postId, ct))!, before, DeliveryEventType.PostChanged, null, null, now, _postFilters, [], ct);
        var current = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, postId, ct))!;
        bool ruleTagged = await PostgresPostTagsRepository.IsRuleTaggedAsync(connection, transaction, postId, PostTagsContent.Hash(current.Base), ct);
        await transaction.CommitAsync(ct);

        return ruleTagged;
    }

    /// <summary>Queues post-tags for a post whose title and text have no done answer, when tagging is on.</summary>
    private async Task QueueTagsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        WoD.Sdk.Beta.Be.Scfd.Extraction.PostEnvelope resolved,
        byte[] contentHash,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (!tagging.IsEnabled || !PostTagsContent.HasContent(resolved))
            return;

        await PostgresPostTagsRepository.QueueAsync(connection, transaction, postId, contentHash, now, ct);
    }
}
