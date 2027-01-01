using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

internal sealed partial class ModulePostBroker
{
    /// <summary>Stores an extraction answer and resolves the post again when it is done and current.</summary>
    /// <remarks>A failed, unavailable or stale answer delivers nothing, and neither does one that was not stored.</remarks>
    /// <returns>Whether the answer was stored, and the revision it raised or null.</returns>
    internal async Task<(bool IsStored, int? NewRevision)> WriteExtractionAsync(PostExtractionRecord record, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await connection.LockPostsAsync(transaction, ct);
        var now = clock.UtcNow;
        if (!await PostgresPostExtractionRepository.WriteAsync(connection, transaction, record, now, extraction.IsResolvingSubjects, ct))
        {
            // What stands in its place was delivered when it was stored; only the queue row is settled.
            await transaction.CommitAsync(ct);

            return (false, null);
        }
        int? revised = null;
        if (record is { Status: ExtractionStatus.Done, Answer: not null, UseCase: PostExtractionConstants.EventUseCase }
            && await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, record.PostId, ct) is { MergedInto: null } post
            && PostTagsContent.Hash(post.Base).AsSpan().SequenceEqual(record.ContentHash)
            && await ResolveAsync(connection, transaction, record.PostId, now, true, ct, onlyIfChanged: true) is { } before)
        {
            var updated = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, record.PostId, ct))!;
            await DeliveryEventWriter.AppendAsync(connection, transaction, updated, before, DeliveryEventType.PostChanged, null, null, now, _postFilters, [], ct);
            revised = updated.Revision;
        }
        else if (record is { Status: ExtractionStatus.Done, Answer: not null, UseCase: PostExtractionConstants.ListingUseCase }
            && await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, record.PostId, ct) is { MergedInto: null } listed
            && PostTagsContent.Hash(listed.Base).AsSpan().SequenceEqual(record.ContentHash))
        {
            await DeliveryEventWriter.AppendExtractedAsync(connection, transaction, listed, ListingAiExtras.Key, ListingAiExtras.Build(record),
                ListingAiExtras.ItemSuffix(record, listed.Revision), now, _postFilters, ct);
        }
        await transaction.CommitAsync(ct);

        return (true, revised);
    }

    /// <summary>Queues extraction for a tagged post when the demand gate wants it and no done answer exists.</summary>
    /// <remarks>Operator-asked tags queue it under a <c>manual</c> source; a repriced listing queues over its answer.</remarks>
    private async Task QueueExtractionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        byte[] contentHash,
        DateTimeOffset now,
        bool explicitRow,
        bool isRepriced,
        CancellationToken ct)
    {
        if (!extraction.IsEnabled && !extraction.IsResolvingSubjects
            || await PostgresPostExtractionRepository.ReadTagsAsync(connection, transaction, postId, contentHash, ct) is not { } tags
            || await QueueLeaveAsync(connection, transaction, postId, contentHash, tags, null, now, ct) || !extraction.IsEnabled)
            return;

        var wanted = await extraction.WantedAsync(ct);
        if (PostExtractionDemand.Match(wanted, tags.SubjectType, tags.Domains) is { } useCase)
            await PostgresPostExtractionRepository.QueueAsync(connection, transaction, postId, contentHash, useCase, now, ct,
                explicitRow: explicitRow, force: isRepriced && useCase == PostExtractionConstants.ListingUseCase);
    }

    /// <summary>Queues the extraction of a resolved post or, for a restored text, its subject resolution.</summary>
    /// <remarks>A restored text keeps its answer, so only the subject follows, unless the price moved after it.</remarks>
    private async Task QueueFollowUpAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        byte[] contentHash,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (!extraction.IsEnabled && !extraction.IsResolvingSubjects)
            return;

        var update = await PostgresPostExtractionRepository.ReadContentUpdateAsync(connection, transaction, postId, contentHash, ct);
        if (update is { IsTextRestored: true, IsRepriced: false } && extraction.IsResolvingSubjects)
            await PostgresSubjectRepository.QueueAsync(connection, transaction, postId, contentHash, now, null, force: false, ct);
        await QueueExtractionAsync(connection, transaction, postId, contentHash, now, explicitRow: false, update.IsRepriced, ct);
    }

    /// <summary>Queues a post out of the subjects and flags that its tags rule out, if an answer may have made any.</summary>
    /// <returns>Whether the tags name neither, so no extraction follows.</returns>
    private async Task<bool> QueueLeaveAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid postId,
        byte[] contentHash,
        ExtractionTags tags,
        Guid? runId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var ruledOut = PostExtractionConstants.RuledOutBy(tags.SubjectType);
        if (extraction.IsResolvingSubjects && ruledOut.Length > 0
            && await PostgresSubjectRepository.HasAnswerAsync(connection, transaction, postId, ruledOut, ct))
            await PostgresSubjectRepository.QueueAsync(connection, transaction, postId, contentHash, now, runId, force: true, ct);

        return PostExtractionConstants.UseCaseFor(tags.SubjectType) is null;
    }

    /// <summary>Queues a post back into the subjects that its former tags ruled out and its new ones do not.</summary>
    /// <remarks>Its answer stands, so nothing extracts it again and no other write queues it.</remarks>
    private async Task QueueReturnAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PostTagsRecord record,
        ExtractionTags former,
        DateTimeOffset now,
        CancellationToken ct)
    {
        string[] returned = [.. PostExtractionConstants.RuledOutBy(former.SubjectType).Except(PostExtractionConstants.RuledOutBy(record.Tags!.SubjectType))];
        if (extraction.IsResolvingSubjects && returned.Length > 0
            && await PostgresSubjectRepository.HasAnswerAsync(connection, transaction, record.PostId, returned, ct))
            await PostgresSubjectRepository.QueueAsync(connection, transaction, record.PostId, record.ContentHash, now, record.Claim?.RunId, force: true, ct);
    }

    /// <summary>Queues the extraction a re-run's done tags lead to, carrying the run.</summary>
    private async Task QueueRerunExtractionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PostTagsRecord record,
        Guid runId,
        bool changed,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (!extraction.IsEnabled && !extraction.IsResolvingSubjects
            || await PostgresPostExtractionRepository.ReadTagsAsync(connection, transaction, record.PostId, record.ContentHash, ct) is not { } tags
            || await QueueLeaveAsync(connection, transaction, record.PostId, record.ContentHash, tags, runId, now, ct) || !extraction.IsEnabled
            || PostExtractionConstants.UseCaseFor(tags.SubjectType) is not { } useCase)
            return;

        var wanted = await extraction.WantedAsync(ct);
        bool demanded = PostExtractionDemand.Match(wanted, tags.SubjectType, tags.Domains) == useCase;
        var (asked, isNamed) = await PostgresReprocessingRepository.ReadAskedUseCasesAsync(
            connection, transaction, runId, ct);
        if (asked.Contains(useCase) && (isNamed || demanded) || changed && demanded)
            await PostgresPostExtractionRepository.QueueAsync(connection, transaction, record.PostId, record.ContentHash, useCase, now, ct,
                runId, record.IsExplicit, force: true);
        else if (demanded)
            await PostgresPostExtractionRepository.QueueAsync(connection, transaction, record.PostId, record.ContentHash, useCase, now, ct,
                runId, record.IsExplicit);
    }
}
