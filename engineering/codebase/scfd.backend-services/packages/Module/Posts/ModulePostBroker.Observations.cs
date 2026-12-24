using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Posts;

internal sealed partial class ModulePostBroker
{
    private static readonly HashSet<string> ObservationReasons =
    [
        "direct_410", "direct_404", "named_redirect", "soft_404", "node_vanished", "absent_from_enumeration", "embed_not_found",
        "mtproto_empty", "delete_update", "provider_error_item", "compliance_delete", "api_missing", "seen_again", "manual",
    ];

    /// <inheritdoc />
    public async Task<Result<PostModel>> ObserveLinkAsync(Guid contentSourceId, LinkObservation observation, Guid? runId = null, CancellationToken cancellationToken = default)
    {
        // Refused before the posts lock is waited for.
        if (ObservationProblem(observation) is { } problem)
            return Invalid<PostModel>(problem);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.LockPostsAsync(transaction, cancellationToken);
        var observed = await ObserveLinkAsync(connection, transaction, contentSourceId, observation, runId, cancellationToken);

        if (observed is Result<PostModel>.Success)
            await transaction.CommitAsync(cancellationToken);

        return observed;
    }

    /// <summary>Records an observation on a transaction that holds the posts lock; the caller commits it.</summary>
    /// <remarks>A failure wrote nothing.</remarks>
    internal async Task<Result<PostModel>> ObserveLinkAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid contentSourceId,
        LinkObservation observation, Guid? runId, CancellationToken cancellationToken)
    {
        if (ObservationProblem(observation) is { } problem)
            return Invalid<PostModel>(problem);

        var link = await PostgresLinkRepository.FindByExternalKeyAsync(connection, transaction, contentSourceId, StoredText.Clean(observation.ExternalKey), cancellationToken);

        if (link is null) return Missing<PostModel>("Link not found in the source.");
        if (runId is { } run && !await PostgresRunRepository.IsRunOfContentSourceAsync(connection, transaction, run, contentSourceId, cancellationToken))
            return Invalid<PostModel>("The observation's run must belong to its source.");

        var now = clock.UtcNow;
        var checkable = await PostgresLinkRepository.IsCheckableAsync(connection, transaction, link.Id, cancellationToken);

        if (!checkable && observation.SignalType != LinkSignalType.Present)
        {
            var abstained = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;

            return Result<PostModel>.Ok(abstained);
        }

        var newest = link.EvidenceAtUtc;
        // Evidence without a time of its own is the newest there is, even when another host's clock runs ahead.
        var observedAt = observation.ObservedAtUtc is { } read ? read.ToMicroseconds() : newest > now ? newest.Value : now;
        var isNewer = observation.ObservedAtUtc is null || newest is null || observedAt > newest;
        // The sighting of a read already saved is a check of the link; it moves no state a second time.
        var isSavedRead = observedAt == newest && observation.SignalType == LinkSignalType.Present && link.Status is LinkStatus.Live or LinkStatus.Relisted;
        var logged = await PostgresLinkRepository.LogCheckAsync(connection, transaction, link.Id, observedAt, observation, runId, cancellationToken);

        if (logged == 0 || !(isNewer || isSavedRead))
        {
            var current = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;

            return Result<PostModel>.Ok(current);
        }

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
            await DeliveryEventWriter.AppendAsync(connection, transaction, changed, before.Status, DeliveryEventType.LinkState, runId, link.Id, now, postFilters, [], cancellationToken);
            // Live links resolve the post first, so a link's state can change what the post says.
            await DeliveryEventWriter.AppendVerdictsAsync(connection, transaction, changed, before, runId, link.Id, now, postFilters, cancellationToken);

            return Result<PostModel>.Ok(changed);
        }

        var post = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;

        return Result<PostModel>.Ok(post);
    }

    private string? ObservationProblem(LinkObservation observation)
    {
        if (string.IsNullOrWhiteSpace(observation.ExternalKey) || !ObservationReasons.Contains(observation.Reason) || !Enum.IsDefined(observation.SignalType))
            return "The observation requires a source-local key, a supported reason and a valid signal.";
        if (observation.ObservedAtUtc is { } stated && stated.Offset != TimeSpan.Zero)
            return "ObservedAtUtc must use UTC.";

        return PostEvidenceRules.IsAhead(observation.ObservedAtUtc, clock.UtcNow)
            ? PostEvidenceRules.AheadMessage(nameof(LinkObservation.ObservedAtUtc))
            : null;
    }
}
