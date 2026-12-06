using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;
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
        var link = await FindLinkAsync(connection, transaction, postSourceId, observation.ExternalKey, cancellationToken);

        if (link is null) return Missing<PostModel>("Link not found in the source and container.");
        if (runId is not null && await connection.ScalarAsync(transaction,
                "SELECT 1 FROM scfd.runs r JOIN scfd.pipelines p ON p.id=r.pipeline_id WHERE r.id=@run AND p.post_source_id=@source", cancellationToken,
                ("run", runId), ("source", postSourceId)) is null)
            return Invalid<PostModel>("The observation's run must belong to its source and container.");

        var now = Now();
        var checkable = await connection.ScalarAsync(transaction, """
            SELECT 1 FROM scfd.post_links l JOIN scfd.post_sources s ON s.id=l.post_source_id
            WHERE l.id=@link AND l.check_capability<>'none' AND l.retired_at IS NULL AND s.state='active' AND s.permission IN ('open','granted')
            """, cancellationToken, ("link", link.Id)) is not null;

        if (!checkable && observation.Signal != LinkSignal.Present)
        {
            var abstained = (await ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await transaction.CommitAsync(cancellationToken);

            return Result<PostModel>.Ok(abstained);
        }

        var logged = await connection.ExecuteAsync(transaction, """
            INSERT INTO scfd.link_check_log(id,link_id,checked_at,method,outcome,http_status,run_id,evidence)
            VALUES(@id,@link,@now,'direct_fetch',@outcome,@status,@run,jsonb_build_object('reason',CAST(@reason AS text)))
            ON CONFLICT(link_id,run_id) WHERE run_id IS NOT NULL DO NOTHING
            """, cancellationToken, ("id", Guid.CreateVersion7(now)), ("link", link.Id),
            ("now", now), ("outcome", observation.Signal.ToString()), ("status", observation.HttpStatus is { } status ? (short)status : null),
            ("run", runId), ("reason", observation.Reason));

        if (logged == 0)
        {
            var replay = (await ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await transaction.CommitAsync(cancellationToken);

            return Result<PostModel>.Ok(replay);
        }

        var missing = Convert.ToInt32(await connection.ScalarAsync(transaction, """
            UPDATE scfd.link_schedule SET last_checked_at=@now,check_count=check_count+1,
                consecutive_missing=CASE WHEN @present THEN 0 ELSE consecutive_missing+1 END,last_outcome=@outcome,
                last_seen_at=CASE WHEN @present THEN @now ELSE last_seen_at END,next_check_at=@next,is_due=true
            WHERE link_id=@link RETURNING consecutive_missing
            """, cancellationToken, ("now", now), ("present", observation.Signal == LinkSignal.Present),
            ("outcome", observation.Signal.ToString()), ("next", now.AddHours(6)), ("link", link.Id)));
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
            await SetLinkStateAsync(connection, transaction, link, next, observation.Reason, runId, now, cancellationToken);
            await ResolveAsync(connection, transaction, link.PostId, now, true, cancellationToken);
            var changed = (await ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
            await DeliveryEventWriter.AppendAsync(connection, transaction, changed, DeliveryEventType.LinkState, runId, link.Id, now, postFilters, cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return Result<PostModel>.Ok(changed);
        }

        var post = (await ReadPostAsync(listingMaps, connection, transaction, link.PostId, cancellationToken))!;
        await transaction.CommitAsync(cancellationToken);

        return Result<PostModel>.Ok(post);
    }

    private static Task<int> SetLinkStateAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, LinkRow link, LinkState next, string reason, Guid? runId, DateTimeOffset now, CancellationToken ct) =>
        connection.ExecuteAsync(transaction, """
            UPDATE scfd.post_links SET state=@state,state_since=@now,last_updated_at=@now,
                gone_at=CASE WHEN @state='gone' THEN @now ELSE NULL END,
                relist_count=relist_count+CASE WHEN @state='relisted' THEN 1 ELSE 0 END WHERE id=@link;
            INSERT INTO scfd.link_events(id,link_id,at,from_state,to_state,reason,run_id)
            VALUES(@id,@link,@now,@from,@state,@reason,@run)
            """, ct, ("state", next.ToString().ToLowerInvariant()), ("now", now), ("link", link.Id),
            ("id", Guid.CreateVersion7(now)), ("from", link.State.ToString().ToLowerInvariant()),
            ("reason", reason), ("run", runId));
}
