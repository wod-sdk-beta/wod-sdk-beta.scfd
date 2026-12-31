using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

internal sealed partial class ModulePostBroker
{
    /// <inheritdoc />
    public async Task<Result<PostModel>> ObserveLinkAsync(
        Guid contentSourceId,
        LinkObservation observation,
        Guid? runId = null,
        CancellationToken cancellationToken = default)
    {
        // Refused before the posts lock is waited for.
        if (observationValidator.Check(observation) is { } problem)
            return Result<PostModel>.Fail(problem);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.LockPostsAsync(transaction, cancellationToken);
        var observed = await ObserveLinkAsync(connection, transaction, contentSourceId, observation, runId, cancellationToken);

        if (observed is not Result<Guid>.Success { Value: var postId })
            return Result<PostModel>.Fail(((Result<Guid>.Failure)observed).Error);

        var post = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, postId, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);

        return Result<PostModel>.Ok(post);
    }

    /// <summary>Records an observation on a transaction that holds the posts lock; the caller commits it.</summary>
    /// <remarks>A failure wrote nothing.</remarks>
    /// <returns>The link's post, or why the observation was refused.</returns>
    internal async Task<Result<Guid>> ObserveLinkAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        Guid contentSourceId,
        LinkObservation observation,
        Guid? runId,
        CancellationToken cancellationToken)
    {
        if (observationValidator.Check(observation) is { } problem)
            return Result<Guid>.Fail(problem);

        var link = await PostgresLinkRepository.FindByExternalKeyAsync(connection, transaction, contentSourceId, StoredText.Clean(observation.ExternalKey), cancellationToken);

        if (link is null) return Result<Guid>.Fail(PostErrors.LinkNotFound());
        if (runId is { } run && !await PostgresRunRepository.IsRunOfContentSourceAsync(connection, transaction, run, contentSourceId, cancellationToken))
            return Result<Guid>.Fail(PostErrors.ObservationRunForeign());

        var now = clock.UtcNow;

        if (!link.IsCheckable && observation.SignalType != LinkSignalType.Present)
            return Result<Guid>.Ok(link.PostId);

        var newest = link.EvidenceAtUtc;
        // Evidence without a time of its own is the newest there is, even when another host's clock runs ahead.
        var observedAt = observation.ObservedAtUtc is { } read ? read.ToMicroseconds() : newest > now ? newest.Value : now;
        var isNewer = observation.ObservedAtUtc is null || newest is null || observedAt > newest;
        // The sighting of a read already saved is a check of the link; it moves no state a second time.
        var isSavedRead = observedAt == newest && observation.SignalType == LinkSignalType.Present && link.Status is LinkStatus.Live or LinkStatus.Relisted;
        var logged = await PostgresLinkRepository.LogCheckAsync(connection, transaction, link.Id, observedAt, observation, runId, cancellationToken);

        if (logged == 0 || !(isNewer || isSavedRead))
            return Result<Guid>.Ok(link.PostId);

        var missing = await PostgresLinkRepository.RecordCheckAsync(connection, transaction, link.Id, observedAt, observation.SignalType, cancellationToken);
        var next = observation.SignalType switch
        {
            _ when !isNewer => link.Status,
            LinkSignalType.Present when link.Status == LinkStatus.Gone => LinkStatus.Relisted,
            LinkSignalType.Present => LinkStatus.Live,
            LinkSignalType.StrongNegative when observation.Reason is "direct_410" or "compliance_delete" or "delete_update" => LinkStatus.Gone,
            LinkSignalType.StrongNegative when missing >= 2 => LinkStatus.Gone,
            _ when link.Status == LinkStatus.Gone => LinkStatus.Gone,
            _ => LinkStatus.Suspect,
        };

        if (next != link.Status)
        {
            var before = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await PostgresLinkRepository.SetStateAsync(connection, transaction, link.Id, link.Status, next, observation.Reason, runId, now, cancellationToken);
            await ResolveAsync(connection, transaction, link.PostId, now, true, cancellationToken);
            var changed = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await DeliveryEventWriter.AppendAsync(connection, transaction, changed, before.Status, DeliveryEventType.LinkState, runId, link.Id, now, _postFilters, [], cancellationToken);
            // Live links resolve the post first, so a link's state can change what the post says.
            await DeliveryEventWriter.AppendVerdictsAsync(connection, transaction, changed, before, runId, link.Id, now, _postFilters, cancellationToken);
        }

        return Result<Guid>.Ok(link.PostId);
    }
}
