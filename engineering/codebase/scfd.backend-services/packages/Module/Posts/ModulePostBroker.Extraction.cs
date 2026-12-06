using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

internal sealed partial class ModulePostBroker
{
    /// <summary>Stores an extraction answer and, for a done <c>extract-event</c> answer about the post's current title and
    /// text, resolves the post again so the answer's kind and estimated dates become a new revision with
    /// <c>post.changed</c>; for a done <c>extract-listing</c> answer about that content, appends <c>post.extracted</c> carrying
    /// <c>extras.listingAi</c> to the subscriptions that hold the post; all in one transaction.</summary>
    /// <remarks>An answer that changes nothing on the post — a listing, the same kind, a stated start — raises no
    /// revision. A failed or unavailable answer, and an answer about content the post has moved past, delivers nothing.</remarks>
    /// <returns>The revision the answer raised, or null.</returns>
    internal async Task<int?> WriteExtractionAsync(PostExtractionRecord record, bool queueSubjects, CancellationToken ct)
    {
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        await connection.LockPostsAsync(transaction, ct);
        var now = Now();
        await PostgresPostExtractionRepository.WriteAsync(connection, transaction, record, now, queueSubjects, ct);
        int? revised = null;
        if (record is { Status: ExtractionStatus.Done, Answer: not null, UseCase: PostExtractionConstants.EventUseCase }
            && await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, record.PostId, ct) is { MergedInto: null } post
            && PostTagsContent.Hash(post.Base).AsSpan().SequenceEqual(record.ContentHash)
            && await ResolveAsync(connection, transaction, record.PostId, now, true, ct, onlyIfChanged: true))
        {
            var updated = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, record.PostId, ct))!;
            await DeliveryEventWriter.AppendAsync(connection, transaction, updated, DeliveryEventType.PostChanged, null, null, now, postFilters, ct);
            revised = updated.Revision;
        }
        else if (record is { Status: ExtractionStatus.Done, Answer: not null, UseCase: PostExtractionConstants.ListingUseCase }
            && await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, record.PostId, ct) is { MergedInto: null } listed
            && PostTagsContent.Hash(listed.Base).AsSpan().SequenceEqual(record.ContentHash))
        {
            await DeliveryEventWriter.AppendExtractedAsync(connection, transaction, listed, ListingAiExtras.Key, ListingAiExtras.Build(record),
                ListingAiExtras.ItemSuffix(record), now, postFilters, ct);
        }
        await transaction.CommitAsync(ct);

        return revised;
    }

    /// <summary>Queues Layer 2 extraction for a post's content once its tags are done: the use case of the tagged subject
    /// type, when the demand gate wants a pair the tags match in the post's container (or in every container) and the
    /// content has no done answer for it.</summary>
    /// <remarks>Runs inside the write's transaction; a host without AI or demand, or a container nothing is wanted in,
    /// skips it before any query. Tags an operator asked for (<paramref name="explicitRow"/>) queue extraction under a
    /// <c>manual</c> source too.</remarks>
    private async Task QueueExtractionAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid postId,
        byte[] contentHash, DateTimeOffset now, CancellationToken ct, bool explicitRow = false)
    {
        if (!extraction.IsEnabled)
            return;

        var wanted = await extraction.WantedAsync(ct);

        if (wanted.Count == 0
            || await PostgresPostExtractionRepository.ReadTagsAsync(connection, transaction, postId, contentHash, ct) is not { } tags)
            return;

        if (PostExtractionDemand.Match(wanted, tags.SubjectType, tags.Domains) is { } useCase)
            await PostgresPostExtractionRepository.QueueAsync(connection, transaction, postId, contentHash, useCase, now, ct,
                explicitRow: explicitRow);
    }

    /// <summary>Queues the extraction a re-run's done tags lead to, carrying the run: forced (a done answer is replaced)
    /// when the run asked for the tagged type's use case, or when the tags extraction reads changed and the demand wants
    /// the pair in the post's container; otherwise as after any tags.</summary>
    /// <remarks>A run over listed or all sources asks only for what the demand wants; one over named posts for any post
    /// tagged with the use case's subject type.</remarks>
    private async Task QueueRerunExtractionAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, PostTagsRecord record, Guid runId,
        bool changed, DateTimeOffset now, CancellationToken ct)
    {
        if (!extraction.IsEnabled
            || await PostgresPostExtractionRepository.ReadTagsAsync(connection, transaction, record.PostId, record.ContentHash, ct) is not { } tags
            || PostExtractionConstants.UseCaseFor(tags.SubjectType) is not { } useCase)
            return;

        var wanted = await extraction.WantedAsync(ct);
        bool demanded = PostExtractionDemand.Match(wanted, tags.SubjectType, tags.Domains) == useCase;
        var (asked, isNamed) = await PostgresReprocessingRepository.AskedAsync(connection, transaction, runId, ct);
        if (asked.Contains(useCase) && (isNamed || demanded) || changed && demanded)
            await PostgresPostExtractionRepository.QueueAsync(connection, transaction, record.PostId, record.ContentHash, useCase, now, ct,
                runId, record.IsExplicit, force: true);
        else if (demanded)
            await PostgresPostExtractionRepository.QueueAsync(connection, transaction, record.PostId, record.ContentHash, useCase, now, ct,
                runId, record.IsExplicit);
    }
}
