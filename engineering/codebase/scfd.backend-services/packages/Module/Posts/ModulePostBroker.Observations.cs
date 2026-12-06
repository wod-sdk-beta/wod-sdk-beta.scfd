using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;

internal sealed partial class ModulePostBroker
{
    private static readonly HashSet<string> ObservationReasons =
    [
        "direct_410", "direct_404", "named_redirect", "soft_404", "node_vanished", "absent_from_enumeration", "embed_not_found",
        "mtproto_empty", "delete_update", "provider_error_item", "compliance_delete", "api_missing", "seen_again", "manual",
    ];

    /// <inheritdoc />
    public async Task<Result<PostModel>> ObserveLinkAsync(Guid postSourceId, LinkObservation observation, Guid? runId = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(observation.ExternalKey) || !ObservationReasons.Contains(observation.Reason) || !Enum.IsDefined(observation.Signal))
            return Invalid<PostModel>("The observation requires a source-local key, a supported reason and a valid signal.");

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await connection.LockPostsAsync(transaction, cancellationToken);
        var link = await PostgresLinkRepository.FindByExternalKeyAsync(connection, transaction, postSourceId, observation.ExternalKey, cancellationToken);

        if (link is null) return Missing<PostModel>("Link not found in the source and container.");
        if (runId is { } run && !await PostgresRunRepository.IsRunOfPostSourceAsync(connection, transaction, run, postSourceId, cancellationToken))
            return Invalid<PostModel>("The observation's run must belong to its source and container.");

        var now = Now();
        var checkable = await PostgresLinkRepository.IsCheckableAsync(connection, transaction, link.Id, cancellationToken);

        if (!checkable && observation.Signal != LinkSignal.Present)
        {
            var abstained = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await transaction.CommitAsync(cancellationToken);

            return Result<PostModel>.Ok(abstained);
        }

        var logged = await PostgresLinkRepository.LogCheckAsync(connection, transaction, link.Id, now, observation, runId, cancellationToken);

        if (logged == 0)
        {
            var replay = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await transaction.CommitAsync(cancellationToken);

            return Result<PostModel>.Ok(replay);
        }

        var missing = await PostgresLinkRepository.RecordCheckAsync(connection, transaction, link.Id, now, observation.Signal, cancellationToken);
        var next = observation.Signal switch
        {
            LinkSignal.Present when link.State == LinkState.Gone => LinkState.Relisted,
            LinkSignal.Present => LinkState.Live,
            LinkSignal.StrongNegative when observation.Reason is "direct_410" or "compliance_delete" or "delete_update" => LinkState.Gone,
            LinkSignal.StrongNegative when missing >= 2 => LinkState.Gone,
            _ when link.State == LinkState.Gone => LinkState.Gone,
            _ => LinkState.Suspect,
        };

        if (next != link.State)
        {
            await PostgresLinkRepository.SetStateAsync(connection, transaction, link.Id, link.State, next, observation.Reason, runId, now, cancellationToken);
            await ResolveAsync(connection, transaction, link.PostId, now, true, cancellationToken);
            var changed = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await DeliveryEventWriter.AppendAsync(connection, transaction, changed, DeliveryEventType.LinkState, runId, link.Id, now, postFilters, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<PostModel>.Ok(changed);
        }

        var post = (await PostgresPostRepository.ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);

        return Result<PostModel>.Ok(post);
    }
}
