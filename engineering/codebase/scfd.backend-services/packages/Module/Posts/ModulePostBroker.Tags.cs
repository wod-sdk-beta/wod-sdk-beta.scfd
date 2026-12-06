using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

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
    Guid? RunId = null,
    bool IsExplicit = false);

/// <summary>Represents what storing an answer did to the post.</summary>
internal sealed record PostTagsWriteResult(bool IsStored, int? NewRevision);

internal sealed partial class ModulePostBroker
{
    /// <summary>Stores a post-tags answer and, for a done answer about the post's current title and text, resolves the
    /// post again so the tags become a new revision with <c>post.changed</c>; all in one transaction.</summary>
    /// <remarks>
    ///   - the answer is keyed by <c>(post_id, content_hash)</c>; a failed or unavailable answer never replaces a done one
    ///   - the write-back keeps the title and text, so its content hash already has a done answer and queues nothing
    ///   - the same resolve writes the event kind of a done <c>extract-event</c> answer about the same content: one revision
    ///   - identical tags leave <c>base</c> unchanged: no revision and no event
    ///   - a done answer clears the queue row for its hash; any other outcome sets the row's retry time and error
    ///   - a done answer about the current content queues the extraction its demand wants (<see cref="QueueExtractionAsync"/>)
    /// </remarks>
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

        var now = Now();
        bool done = record.Status == ExtractionStatus.Done && record.Tags is not null;
        string? before = done && record.RunId is not null
            ? await PostgresPostTagsRepository.ReadExtractionInputsAsync(connection, transaction, record.PostId, record.ContentHash, ct) : null;
        await PostgresPostTagsRepository.UpsertAnswerAsync(connection, transaction, record, done, now, ct);

        int? revised = null;
        bool current = post.MergedInto is null && PostTagsContent.Hash(post.Base).AsSpan().SequenceEqual(record.ContentHash);
        if (done && current && await ResolveAsync(connection, transaction, record.PostId, now, true, ct, onlyIfChanged: true))
        {
            var updated = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, record.PostId, ct))!;
            await DeliveryEventWriter.AppendAsync(connection, transaction, updated, DeliveryEventType.PostChanged, null, null, now, postFilters, ct);
            revised = updated.Revision;
        }
        if (done && current && record.RunId is { } runId)
            await QueueRerunExtractionAsync(connection, transaction, record, runId,
                before != await PostgresPostTagsRepository.ReadExtractionInputsAsync(connection, transaction, record.PostId, record.ContentHash, ct), now, ct);
        else if (done && current)
            await QueueExtractionAsync(connection, transaction, record.PostId, record.ContentHash, now, ct, record.IsExplicit);
        await PostgresPostTagsRepository.SettleWorkAsync(connection, transaction, record, done, ct);
        await transaction.CommitAsync(ct);

        return new(true, revised);
    }

    /// <summary>Writes the tags the post's source sections imply, in code, when its current title and text have no done answer:
    /// a done <c>scfd.post_tags</c> row with no model, which the resolve then overlays as tier <c>Rules</c> tags in the same
    /// write, so the post raises no extra revision and no event, and queues no tagging.</summary>
    /// <remarks>
    ///   - applies only when tagging is on, and only when every link supplying the title and text sits in a section that
    ///     declares tags (<see cref="ImpliedTagResolver"/>); any other post is left to the model
    ///   - a done answer for the content, a model's included, is never replaced; a failed or unavailable one is
    ///   - the row's <c>prompt_hash</c> reads <c>rule:section-implied@1</c>, which tells it from a model answer
    ///   - the row records the revision the write gives the post (<c>bump</c> more than its stored one); the result is the
    ///     stored tags to overlay, or null when the post is not section-implied
    /// </remarks>
    private async Task<StoredPostTags?> WriteImpliedTagsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId, WoW.Two.Sdk.Beta.Be.Scfd.Extraction.PostEnvelope resolved, IReadOnlyDictionary<string, Guid> provenance, byte[] contentHash,
        int bump, DateTimeOffset now, CancellationToken ct)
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

    /// <summary>Gives a post whose source sections imply tags those tags now instead of a tagging call, for a worker that
    /// claimed its queued <c>post-tags</c> row (<c>post-tags backfill</c>, or a re-run no operator named a post or source for):
    /// the post resolves again, and a changed <c>base</c> raises its revision with <c>post.changed</c>, as any tag write does.</summary>
    /// <returns>Whether the post's current title and text now have tags a rule wrote, so no model need tag them.</returns>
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

        var now = Now();
        if (await ResolveAsync(connection, transaction, postId, now, true, ct, onlyIfChanged: true))
            await DeliveryEventWriter.AppendAsync(connection, transaction,
                (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, postId, ct))!, DeliveryEventType.PostChanged, null, null, now, postFilters, ct);
        var current = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, postId, ct))!;
        bool ruleTagged = await PostgresPostTagsRepository.IsRuleTaggedAsync(connection, transaction, postId, PostTagsContent.Hash(current.Base), ct);
        await transaction.CommitAsync(ct);

        return ruleTagged;
    }

    /// <summary>Queues post-tags for a post whose title and text have no done answer, when tagging is on and every source
    /// supplying them processes automatically; a waiting row takes the newer content and starts its attempts over.</summary>
    private async Task QueueTagsAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId,
        WoW.Two.Sdk.Beta.Be.Scfd.Extraction.PostEnvelope resolved, byte[] contentHash, DateTimeOffset now, CancellationToken ct)
    {
        if (!tagging.IsEnabled || !PostTagsContent.HasContent(resolved))
            return;

        await PostgresPostTagsRepository.QueueAsync(connection, transaction, postId, contentHash, now, ct);
    }
}
