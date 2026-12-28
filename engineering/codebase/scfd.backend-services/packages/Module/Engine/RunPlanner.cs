using System.Text.Json;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Freezes adapters and seeds the durable frontier in the queue transaction.</summary>
internal static class RunPlanner
{
    /// <summary>Holds the longest address, in bytes, a target may have.</summary>
    /// <remarks>A row of the unique index over a run's targets holds 2,704 bytes, its run and step included.</remarks>
    internal const int MaxAddressLength = 2500;

    /// <summary>Holds how many due links one read takes while a check or refresh run is filled.</summary>
    private const int DueLinkPage = 2000;

    /// <summary>Queues a pipeline's run of one kind, or returns its active one.</summary>
    /// <remarks>Refuses a source this host has not loaded, before it creates or reuses a run.</remarks>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The queue transaction.</param>
    /// <param name="pipeline">The pipeline to run.</param>
    /// <param name="source">The pipeline's source.</param>
    /// <param name="readers">Which reader serves each source.</param>
    /// <param name="services">The host's services.</param>
    /// <param name="kind">The kind of work to queue.</param>
    /// <param name="now">The clock's time.</param>
    /// <param name="scheduleId">The schedule row that triggered the run, or null for a manual start.</param>
    /// <param name="scheduledFor">The slot the run covers, or null for the current time.</param>
    /// <param name="eligibleContentSourceIds">The sources this host loaded, as of one snapshot.</param>
    /// <param name="ct">The token that cancels the call.</param>
    /// <param name="outcome">Receives whether the call inserted a run, or null.</param>
    /// <returns>The run's id, or the error that stopped it.</returns>
    internal static async Task<Result<Guid>> QueueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PipelineModel pipeline,
        ContentSourceModel source,
        SourceReaders readers,
        IServiceProvider services,
        WorkType kind,
        DateTimeOffset now,
        Guid? scheduleId,
        DateTimeOffset? scheduledFor,
        IReadOnlySet<Guid> eligibleContentSourceIds,
        CancellationToken ct,
        QueueOutcome? outcome = null)
    {
        PipelineTargetSelection? selection;
        // No key lock: a tick locks one pipeline after another, and an import holds the keys of several at once.
        await using (NpgsqlCommand gate = connection.Command(transaction,
            "SELECT status, plan->'selection' FROM scfd.pipelines WHERE id = @id FOR NO KEY UPDATE", ("id", pipeline.Id)))
        await using (NpgsqlDataReader reader = await gate.ExecuteReaderAsync(ct))
        {
            if (!await reader.ReadAsync(ct) || reader.GetString(0) != "active")
                return Result<Guid>.Fail(AppErrorFactory.Conflict("The pipeline is not active."));

            selection = reader.IsDBNull(1) ? null
                : JsonSerializer.Deserialize<PipelineTargetSelection>(reader.GetString(1), JsonOptionsConstants.Default);
        }

        if (!source.IsTurnedOn)
            return Result<Guid>.Fail(ContentSourceCatalogConstants.TurnedOff());
        if (source.Status != ContentSourceStatus.Active)
            return Result<Guid>.Fail(AppErrorFactory.Forbidden("The source is not available for fetching."));
        if (ContentSourceImportConstants.IsImport(source))
            return Result<Guid>.Fail(AppErrorFactory.Forbidden("An import source takes submitted listings and has nothing to read."));
        if (!eligibleContentSourceIds.Contains(source.Id))
            return Result<Guid>.Fail(AppErrorFactory.Conflict("This host has not loaded the package of the source."));

        var stage = StageOptions(pipeline, kind);

        if (stage?.IsDisabled is true)
            return Result<Guid>.Fail(AppErrorFactory.Conflict("This stage is disabled."));
        if (kind == WorkType.PostContentProcessing
            && await CaptureProcessors.PreflightAsync(CaptureProcessors.Resolve(services, stage), source, stage!, ct,
                automatic: scheduleId is not null) is { } processingError)
            return Result<Guid>.Fail(processingError);

        await using (NpgsqlCommand active = connection.Command(transaction,
            "SELECT id FROM scfd.runs WHERE pipeline_id = @pipeline AND type = @kind AND status IN ('queued','running','paused')",
            ("pipeline", pipeline.Id), ("kind", SnakeCaseEnum<WorkType>.ToText(kind))))
        {
            if (await active.ExecuteScalarAsync(ct) is Guid existing)
                return Result<Guid>.Ok(existing);
        }

        ISourceAdapter? adapter = readers.Of(source);
        AdapterDescriptor descriptor = adapter?.Describe(source) ?? new AdapterDescriptor { Steps = [], Plans = new Dictionary<WorkType, IReadOnlyList<string>>() };

        if (ContentSourceAddress.Resolve(source, descriptor) is null)
            return Result<Guid>.Fail(AppErrorFactory.Validation("The adapter's source address is invalid."));

        var steps = StageSteps(descriptor, kind);
        if (kind == WorkType.PostContentProcessing)
            descriptor = descriptor with
            {
                Steps = [.. descriptor.Steps, new StepDescriptor { Key = PostgresProcessingRepository.Step, RoleType = StepRoleType.Extract }],
            };
        var catalog = kind == WorkType.PostPreviewCapture ? DiscoverySection(adapter, source, pipeline.Scope) : null;
        bool available = steps.Count > 0 && (kind != WorkType.PostPreviewCapture || catalog is not null);

        // A scheduled slot with nothing due queues no run and is passed without a stamp; a manual run records no_items.
        if (kind == WorkType.PostFollowUpCapture && scheduleId is not null && available
            && !await PostgresDiscoveryRepository.HasAnyDueAsync(connection, transaction, pipeline, source, now, ct))
            return Result<Guid>.Fail(AppErrorFactory.Conflict("Nothing is due to collect."));
        // A scheduled Post Content Processing slot with no reading to process passes the same way.
        if (kind == WorkType.PostContentProcessing && scheduleId is not null && available
            && !await PostgresProcessingRepository.HasAnyDueAsync(connection, transaction, pipeline, source, stage!, now, ct))
            return Result<Guid>.Fail(AppErrorFactory.Conflict("Nothing is due to process."));

        string? initialTarget = null;
        if (available && kind is not (WorkType.Check or WorkType.Refresh or WorkType.PostFollowUpCapture or WorkType.PostContentProcessing))
        {
            initialTarget = catalog?.Url ?? pipeline.Scope.Url
                ?? descriptor.SourceUrl ?? DefaultTarget(source, steps[0] == "enumerate");

            if (!IsInScope(initialTarget, source, pipeline.Scope, descriptor))
                return Result<Guid>.Fail(AppErrorFactory.Validation("The pipeline URL must remain on its registered source host."));

            if (pipeline.Scope.Parameters.Count > 0)
            {
                var url = new UriBuilder(initialTarget);
                var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(url.Query)
                    .ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
                foreach ((string key, string value) in pipeline.Scope.Parameters)
                    query[key] = value;
                url.Query = string.Join('&', query.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .Select(pair => Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
                initialTarget = url.Uri.AbsoluteUri;
            }
        }
        // A full or new walk and a Post FollowUp Capture batch end by their own measure, so no request budget applies.
        // A batch counts listings, and one page can hold several captures, so none of them may cut it.
        bool wholeWalk = stage?.WalkType is DiscoveryWalkType.Full or DiscoveryWalkType.New;
        var limits = kind switch
        {
            WorkType.PostPreviewCapture => pipeline.Limits with { MaxPages = null, MaxRequests = wholeWalk ? null : pipeline.Limits.MaxRequests },
            WorkType.PostFollowUpCapture => pipeline.Limits with { MaxItems = null, MaxRequests = null },
            _ => pipeline.Limits,
        };
        if (adapter is IContentSourceRunLimitsResolver resolver)
            limits = resolver.ResolveRunLimits(source, limits, kind);

        if (RegistrationRules.ValidateLimits(limits) is { } limitError)
            return Result<Guid>.Fail(limitError);

        // The listing the pipeline's selection describes; a follow-up reads ads that listings showed earlier.
        string? section = kind switch
        {
            WorkType.Capture or WorkType.PostPreviewCapture or WorkType.Sweep => initialTarget,
            WorkType.PostFollowUpCapture => DiscoverySection(adapter, source, pipeline.Scope)?.Url,
            _ => null,
        };

        var frozen = new FrozenRun(pipeline with { Limits = limits }, source, adapter?.Key ?? "unavailable", descriptor)
        {
            Type = kind, Stage = stage,
            CatalogEntry = kind == WorkType.PostPreviewCapture && initialTarget is not null ? PostgresDiscoveryRepository.Address(initialTarget) : null,
            Selection = selection,
            SectionUrl = section is null ? null : PostgresDiscoveryRepository.Address(section),
        };
        Guid runId = Guid.CreateVersion7(now);
        int inserted = await connection.ExecuteAsync(transaction,
            """
            INSERT INTO scfd.runs(id,pipeline_id,schedule_id,type,trigger_type,scheduled_for,frozen,status,steps,
                queued_at,finished_at,fetch_outcome_type,completion_reason_type,message,new_posts)
            VALUES(@id,@pipeline,@schedule,@kind,@trigger,@slot,@frozen::jsonb,@status,@steps::jsonb,@now,
                @finished,@outcome,@reason,@message,0)
            ON CONFLICT (pipeline_id,type,scheduled_for) DO NOTHING
            """, ct,
            ("id", runId), ("pipeline", pipeline.Id), ("schedule", scheduleId),
            ("kind", SnakeCaseEnum<WorkType>.ToText(kind)), ("trigger", SnakeCaseEnum<RunTriggerType>.ToText(scheduleId is null ? RunTriggerType.Manual : RunTriggerType.Schedule)),
            ("slot", scheduledFor ?? now), ("frozen", StoreJson.Write(frozen)), ("status", available ? "queued" : "failed"),
            ("steps", StoreJson.Write(steps)), ("now", now), ("finished", available ? null : now),
            ("outcome", available ? null : "capability_unavailable"), ("reason", available ? null : "source_outcome"),
            ("message", available ? null : kind == WorkType.PostPreviewCapture && catalog is null
                ? "This pipeline has no published discovery catalog." : "No registered adapter offers this work kind."));
        if (inserted == 0)
        {
            // The slot already had its run, which has ended: it is returned as it stands and gets no more work.
            await using NpgsqlCommand taken = connection.Command(transaction,
                "SELECT id FROM scfd.runs WHERE pipeline_id=@pipeline AND type=@kind AND scheduled_for=@slot",
                ("pipeline", pipeline.Id), ("kind", SnakeCaseEnum<WorkType>.ToText(kind)), ("slot", scheduledFor ?? now));

            return Result<Guid>.Ok((Guid)(await taken.ExecuteScalarAsync(ct))!);
        }
        if (outcome is not null)
        {
            outcome.IsCreated = true;
            outcome.HasFailed = !available;
        }
        if (!available)
            return Result<Guid>.Ok(runId);

        if (kind == WorkType.PostPreviewCapture)
        {
            await PostgresDiscoveryRepository.SeedCatalogAsync(connection, transaction, frozen, runId, steps[0], frozen.CatalogEntry!,
                restart: wholeWalk, now, ct);
        }
        else if (kind == WorkType.PostFollowUpCapture)
        {
            await PostgresDiscoveryRepository.SeedDetailsAsync(connection, transaction, frozen, runId, steps[0], now, ct);
        }
        else if (kind == WorkType.PostContentProcessing)
        {
            await PostgresProcessingRepository.SeedAsync(connection, transaction, frozen, runId, now, ct);
        }
        else if (kind is WorkType.Check or WorkType.Refresh)
        {
            var links = await ReadDueLinksAsync(connection, transaction, frozen, now, ct);
            await EnqueueRangeAsync(connection, transaction, frozen, runId, [.. links.Select(link => new StepTarget
            {
                StepKey = steps[0], Target = link.Url,
                Payload = JsonSerializer.SerializeToElement(new { linkId = link.Id, externalKey = link.ExternalKey }),
            })], now, ct);
        }
        else
        {
            await EnqueueAsync(connection, transaction, frozen, runId, new StepTarget { StepKey = steps[0], Target = initialTarget! }, now, ct);
        }

        await connection.ExecuteAsync(transaction,
            """
            UPDATE scfd.runs SET status='completed',completion_reason_type=@reason,finished_at=@now
            WHERE id=@id AND NOT EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@id)
            """, ct, ("id", runId), ("now", now), ("reason", SnakeCaseEnum<RunReasonType>.ToText(RunReasonType.NoItems)));

        return Result<Guid>.Ok(runId);
    }

    /// <summary>Reads the known links a check or refresh run takes, the longest due first.</summary>
    /// <remarks>Reads on past the links no run of the pipeline can queue, so they never use up its limit.</remarks>
    private static async Task<List<(Guid Id, string Url, string ExternalKey)>> ReadDueLinksAsync(NpgsqlConnection connection,
        NpgsqlTransaction transaction, FrozenRun frozen, DateTimeOffset now, CancellationToken ct)
    {
        int limit = frozen.Pipeline.Limits.MaxProbes ?? frozen.Pipeline.Limits.MaxItems ?? 2000;
        var links = new List<(Guid Id, string Url, string ExternalKey)>();
        for (int read = DueLinkPage, skip = 0; read == DueLinkPage && links.Count < limit; skip += read)
        {
            // The source's pipelines share its links: one that another active one's run holds, or a worker reads, is left to it.
            await using NpgsqlCommand known = connection.Command(transaction,
                """
                SELECT l.id,l.url,l.external_key FROM scfd.post_links l LEFT JOIN scfd.link_schedule s ON s.link_id=l.id
                WHERE l.content_source_id=@source AND l.retired_at IS NULL
                  AND (@refresh OR s.next_check_at IS NULL OR s.next_check_at<=@now)
                  AND l.check_capability <> 'none'
                  AND NOT EXISTS (
                    SELECT 1 FROM scfd.work_item w JOIN scfd.runs r ON r.id=w.run_id JOIN scfd.pipelines p ON p.id=w.pipeline_id
                    WHERE w.state IN ('queued','running') AND r.type IN ('check','refresh')
                      AND (p.status='active' OR w.state='running' AND w.lease_until>@now)
                      AND p.content_source_id=@source AND w.payload->>'linkId'=l.id::text)
                ORDER BY s.next_check_at NULLS FIRST,l.id LIMIT @page OFFSET @skip
                """, ("source", frozen.ContentSource.Id), ("refresh", frozen.Type == WorkType.Refresh),
                ("now", now), ("page", DueLinkPage), ("skip", skip));
            await using NpgsqlDataReader reader = await known.ExecuteReaderAsync(ct);
            for (read = 0; await reader.ReadAsync(ct); read++)
                if (links.Count < limit && IsInScope(reader.GetString(1), frozen.ContentSource, frozen.Pipeline.Scope, frozen.Adapter)
                    && PostgresDiscoveryRepository.Address(reader.GetString(1)).Length <= MaxAddressLength)
                    links.Add((reader.GetGuid(0), reader.GetString(1), reader.GetString(2)));
        }

        return links;
    }

    internal static PipelineStageOptions? StageOptions(PipelineModel pipeline, WorkType kind) =>
        pipeline.Schedules.FirstOrDefault(row => row.Type == kind)?.Stage ?? kind switch
        {
            WorkType.PostPreviewCapture => new PipelineStageOptions { BatchSize = pipeline.Limits.MaxPages ?? 10 },
            WorkType.PostFollowUpCapture => new PipelineStageOptions { BatchSize = Math.Min(pipeline.Limits.MaxItems ?? 50, PipelineConstants.MaxPostFollowUpCaptureBatch) },
            WorkType.PostContentProcessing => new PipelineStageOptions { BatchSize = 50 },
            _ => null,
        };

    internal static IReadOnlyList<string> StageSteps(AdapterDescriptor descriptor, WorkType kind) => kind switch
    {
        WorkType.PostPreviewCapture => (descriptor.Plans.GetValueOrDefault(WorkType.PostPreviewCapture)
            ?? descriptor.Plans.GetValueOrDefault(WorkType.Capture) ?? [])
            .Where(key => descriptor.Steps.Any(step => step.Key == key && step.RoleType == StepRoleType.Enumerate)).ToArray(),
        WorkType.PostFollowUpCapture => descriptor.Steps.Where(step => step.RoleType == StepRoleType.Detail && !step.IsOptional)
            .Select(step => step.Key).Take(1).ToArray(),
        WorkType.PostContentProcessing => [PostgresProcessingRepository.Step],
        _ => descriptor.Plans.GetValueOrDefault(kind) ?? [],
    };

    internal static ContentSourceSectionDefinition? DiscoverySection(ISourceAdapter? adapter, ContentSourceModel source, PipelineScope scope)
    {
        if (adapter is not IContentSourceSectionCatalog registry || scope.Parameters.Count != 0)
            return null;

        var descriptor = adapter.Describe(source);
        var sections = registry.Sections(source).Where(section => IsInScope(section.Url, source, scope, descriptor)).ToArray();

        if (scope.Url is null)
            return sections.Length == 1 ? sections[0] : null;

        var (key, _) = RegistrationRules.CanonicalScopeKey(new PipelineScope { Url = scope.Url });
        return key is null ? null : sections.FirstOrDefault(section =>
            RegistrationRules.CanonicalScopeKey(new PipelineScope { Url = section.Url }).ScopeKey == key);
    }

    /// <summary>Returns where a run starts when nothing names a page: the source's address or its sitemap.</summary>
    private static string DefaultTarget(ContentSourceModel source, bool isSitemap) =>
        source.Url is not { } url ? string.Empty : isSitemap ? new Uri(url, "/sitemap.xml").AbsoluteUri : url.AbsoluteUri;

    internal static bool IsInScope(string target, ContentSourceModel source, PipelineScope scope, AdapterDescriptor? descriptor = null)
    {
        if (ContentSourceAddress.Resolve(source, descriptor) is not { } address
            || !Uri.TryCreate(target, UriKind.Absolute, out Uri? uri) || !address.HasOrigin(uri))
            return false;
        if (Uri.TryCreate(scope.Url, UriKind.Absolute, out Uri? root))
            return address.HasOrigin(root) && uri.Scheme == root.Scheme && uri.Port == root.Port && scope.HasUrl(target);

        return !scope.IsRestrictedToPath && uri.IsDefaultPort;
    }

    /// <summary>Queues one target of a run, unless the run cannot queue it or its page limit is reached.</summary>
    internal static async Task<EnqueueResultType> EnqueueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        Guid runId,
        StepTarget target,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (ToWorkRow(frozen, target, now) is not { } row)
            return EnqueueResultType.Skipped;

        if (frozen.Pipeline.Limits.MaxPages is { } pageLimit && PageSteps(frozen) is var pageSteps
            && pageSteps.Contains(row.Step, StringComparer.Ordinal))
        {
            // Admission runs under the run's row lock and counts the whole frontier, queued work included.
            await using NpgsqlCommand count = connection.Command(transaction,
                """
                SELECT CASE WHEN EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@run AND step=@step AND target=@target)
                    THEN -1 ELSE (SELECT count(*)::int FROM scfd.work_item WHERE run_id=@run AND step=ANY(@pages)) END
                """, ("run", runId), ("step", row.Step), ("target", row.Target), ("pages", pageSteps));
            int admitted = (int)(await count.ExecuteScalarAsync(ct))!;

            if (admitted < 0)
                return EnqueueResultType.Skipped;
            if (admitted >= pageLimit)
                return EnqueueResultType.PageLimit;
        }

        HashSet<Guid> added = await InsertRangeAsync(connection, transaction, frozen, runId, [row], now, ct);

        return added.Count == 0 ? EnqueueResultType.Skipped : EnqueueResultType.Enqueued;
    }

    /// <summary>Queues a run's targets in their order, in one write; tells which of them it queued.</summary>
    internal static async Task<bool[]> EnqueueRangeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        Guid runId,
        IReadOnlyList<StepTarget> targets,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var queued = new bool[targets.Count];

        // A page limit counts the run's frontier before each insert, so its pages are queued one at a time.
        if (frozen.Pipeline.Limits.MaxPages is not null && PageSteps(frozen) is var pageSteps
            && targets.Any(target => pageSteps.Contains(target.StepKey, StringComparer.Ordinal)))
        {
            for (int index = 0; index < targets.Count; index++)
                queued[index] = await EnqueueAsync(connection, transaction, frozen, runId, targets[index], now, ct) == EnqueueResultType.Enqueued;

            return queued;
        }

        WorkRow?[] rows = [.. targets.Select(target => ToWorkRow(frozen, target, now))];
        HashSet<Guid> added = await InsertRangeAsync(connection, transaction, frozen, runId, [.. rows.OfType<WorkRow>()], now, ct);

        for (int index = 0; index < targets.Count; index++)
            queued[index] = rows[index] is { } row && added.Contains(row.Id);

        return queued;
    }

    /// <summary>Builds the work item a target becomes, or null when the run cannot queue it.</summary>
    private static WorkRow? ToWorkRow(FrozenRun frozen, StepTarget target, DateTimeOffset now)
    {
        StepDescriptor? step = frozen.Adapter.Steps.SingleOrDefault(candidate => candidate.Key == target.StepKey);
        var contentSourceAddress = ContentSourceAddress.Resolve(frozen.ContentSource, frozen.Adapter);

        if (step is null || contentSourceAddress is null
            || (frozen.Type != WorkType.PostContentProcessing && !IsInScope(target.Target, frozen.ContentSource, frozen.Pipeline.Scope, frozen.Adapter)))
            return null;

        frozen.Pipeline.Steps.TryGetValue(step.Key, out StepOverride? change);

        if (step.IsOptional && change?.IsEnabled != true)
            return null;

        string address = frozen.Type == WorkType.PostContentProcessing ? target.Target : PostgresDiscoveryRepository.Address(target.Target);

        if (address.Length > MaxAddressLength)
            return null;

        StepCapabilityPolicy? policy = frozen.ContentSource.CapabilityPolicy.Steps.GetValueOrDefault(step.Key);
        string lane = frozen.Type == WorkType.PostContentProcessing ? PostgresProcessingRepository.Step
            : change?.Lane ?? policy?.Lane ?? frozen.ContentSource.CapabilityPolicy.Defaults?.Lane ?? step.Lane;
        // A stage with its own gap or parallel fetches paces itself; the plan carries it, so queued work keeps it.
        StepRequirements requirements = frozen.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture
            && frozen.Stage is { } tuned && (tuned.GapMs is not null || tuned.Parallel > 1)
            ? step.Requires with { Pace = new() { Gap = tuned.GapMs is { } gapMs ? TimeSpan.FromMilliseconds(gapMs) : null } }
            : step.Requires;
        var plan = new ResolvedPlan { StepKey = step.Key, HostKey = contentSourceAddress.HostKey, Lane = lane, Requirements = requirements };

        return new(Guid.CreateVersion7(now), step.Key, plan.HostKey, lane, StoreJson.Write(plan), address,
            StoredText.CleanJson(target.Payload), (short)(target.PriorityLevel ?? WorkPriorityLevel.Fresh));
    }

    /// <summary>Writes a run's work items, their host and lanes first; returns the ids of those it added.</summary>
    private static async Task<HashSet<Guid>> InsertRangeAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, FrozenRun frozen,
        Guid runId, WorkRow[] rows, DateTimeOffset now, CancellationToken ct)
    {
        var added = new HashSet<Guid>();

        if (rows.Length == 0)
            return added;

        // One source has one host, so every item of a run waits for the same one.
        await using NpgsqlCommand command = connection.Command(transaction,
            """
            INSERT INTO scfd.host_state(host_key,next_allowed_at,updated_at) VALUES(@host,@now,@now) ON CONFLICT DO NOTHING;
            INSERT INTO scfd.host_lane(host_key,lane) SELECT DISTINCT @host,lane FROM unnest(@lanes) lane ON CONFLICT DO NOTHING;
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,lane,plan_ref,route,target,payload,
                priority,due_at,not_before,created_at,section_url)
            SELECT id,@run,@pipeline,@host,step,lane,plan::jsonb,'static',target,payload::jsonb,priority,@now,@now,@now,@section
            FROM unnest(@ids,@steps,@lanes,@plans,@targets,@payloads,@priorities) WITH ORDINALITY
                AS item(id,step,lane,plan,target,payload,priority,position)
            ORDER BY position
            ON CONFLICT(run_id,step,target) DO NOTHING
            RETURNING id
            """, ("run", runId), ("pipeline", frozen.Pipeline.Id), ("host", rows[0].HostKey), ("now", now),
            // A follow-up's ads each take the listing that showed them, which its seed writes.
            ("section", frozen.Type == WorkType.PostFollowUpCapture ? null : frozen.SectionUrl),
            ("ids", rows.Select(row => row.Id).ToArray()), ("steps", rows.Select(row => row.Step).ToArray()),
            ("lanes", rows.Select(row => row.Lane).ToArray()), ("plans", rows.Select(row => row.Plan).ToArray()),
            ("targets", rows.Select(row => row.Target).ToArray()), ("payloads", rows.Select(row => row.Payload).ToArray()),
            ("priorities", rows.Select(row => row.Priority).ToArray()));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            added.Add(reader.GetGuid(0));

        return added;
    }

    /// <summary>Names the steps whose pages count against <see cref="PipelineLimits.MaxPages"/>.</summary>
    /// <remarks>A run whose plan reads listings counts its detail pages too; others count listing pages only.</remarks>
    internal static string[] PageSteps(FrozenRun frozen)
    {
        IReadOnlyList<string> plan = frozen.Adapter.Plans.GetValueOrDefault(frozen.Type) ?? [];
        bool readsListings = frozen.Adapter.Steps.Any(step => step.RoleType == StepRoleType.Enumerate && plan.Contains(step.Key));
        return [.. frozen.Adapter.Steps
            .Where(step => step.RoleType == StepRoleType.Enumerate || (readsListings && step.RoleType == StepRoleType.Detail))
            .Select(step => step.Key)];
    }

    /// <summary>Holds how long a known detail's last read counts as recent when the run states no cadence.</summary>
    internal static readonly TimeSpan DefaultRecentRead = TimeSpan.FromHours(6);

    /// <summary>Orders a page result's follow-up targets for admission, new items first.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The completion transaction.</param>
    /// <param name="frozen">The run's frozen plan.</param>
    /// <param name="targets">The result's follow-up targets, in page order.</param>
    /// <param name="now">The clock's time.</param>
    /// <param name="ct">The token that cancels the call.</param>
    internal static async Task<IReadOnlyList<StepTarget>> OrderForAdmissionAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        IReadOnlyList<StepTarget> targets,
        DateTimeOffset now,
        CancellationToken ct)
    {
        if (targets.Count < 2)
            return targets;

        var detailSteps = frozen.Adapter.Steps.Where(step => step.RoleType == StepRoleType.Detail).Select(step => step.Key)
            .ToHashSet(StringComparer.Ordinal);
        string?[] addresses = [.. targets.Select(target => detailSteps.Contains(target.StepKey) ? TryAddress(target.Target) : null)];

        if (!addresses.Any(address => address is not null))
            return targets;

        Dictionary<string, DateTimeOffset?> known = await ReadKnownDetailsAsync(connection, transaction, frozen,
            [.. addresses.OfType<string>().Distinct(StringComparer.Ordinal)], ct);
        DateTimeOffset staleBefore = now - RecentReadWindow(frozen, now);

        int Group(int index) => !detailSteps.Contains(targets[index].StepKey) ? 1
            : addresses[index] is not { } address || !known.TryGetValue(address, out DateTimeOffset? lastRead) ? 0
            : lastRead is { } read && read >= staleBefore ? 3 : 2;
        DateTimeOffset LastRead(int index) => Group(index) == 2 && addresses[index] is { } address
            ? known[address] ?? DateTimeOffset.MinValue : DateTimeOffset.MinValue;

        return [.. Enumerable.Range(0, targets.Count).OrderBy(Group).ThenBy(LastRead).Select(index => targets[index])];
    }

    /// <summary>Gets how long ago a known detail may have been read for the run to count it as recent.</summary>
    /// <param name="frozen">The run's frozen plan.</param>
    /// <param name="now">The clock's time.</param>
    internal static TimeSpan RecentReadWindow(FrozenRun frozen, DateTimeOffset now)
    {
        ScheduleModel? schedule = frozen.Pipeline.Schedules.FirstOrDefault(row => row.Type == frozen.Type)
            ?? frozen.Pipeline.Schedules.FirstOrDefault(row => row.Type == WorkType.Capture);

        if (schedule is null)
            return DefaultRecentRead;
        if (schedule.ModeType == ScheduleModeType.Cron)
        {
            try
            {
                var live = schedule with { IsEnabled = true, Window = null };

                if (ScheduleCalculator.Next(live, now) is { } first && ScheduleCalculator.Next(live, first) is { } second && second > first)
                    return second - first;
            }
            catch (Exception error) when (error is ArgumentException or Cronos.CronFormatException or TimeZoneNotFoundException)
            {
                return DefaultRecentRead;
            }

            return DefaultRecentRead;
        }

        return schedule.Every is { } every && every > TimeSpan.Zero ? every : DefaultRecentRead;
    }

    private static string? TryAddress(string target) =>
        Uri.TryCreate(target, UriKind.Absolute, out _) ? PostgresDiscoveryRepository.Address(target) : null;

    /// <summary>Maps each detail address the source holds a link for to when that link was last seen alive.</summary>
    private static async Task<Dictionary<string, DateTimeOffset?>> ReadKnownDetailsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        string[] addresses,
        CancellationToken ct)
    {
        // The hash is of the normalized address, so any form of it matches.
        var byKey = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string address in addresses)
            byKey.TryAdd(Convert.ToHexString(ModulePostBroker.UrlKey(address)), address);
        var wanted = addresses.ToHashSet(StringComparer.Ordinal);
        var known = new Dictionary<string, DateTimeOffset?>(StringComparer.Ordinal);
        await using NpgsqlCommand command = connection.Command(transaction,
            """
            SELECT l.external_key,l.url,l.url_key,l.status,s.last_seen_at
            FROM scfd.post_links l LEFT JOIN scfd.link_schedule s ON s.link_id=l.id
            WHERE l.content_source_id=@source
              AND (l.external_key=ANY(@addresses) OR l.url_key=ANY(@keys))
            """, ("source", frozen.ContentSource.Id), ("addresses", addresses),
            ("keys", byKey.Keys.Select(Convert.FromHexString).ToArray()));
        await using NpgsqlDataReader reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            DateTimeOffset? seen = reader.GetString(3) is "suspect" or "gone" || reader.IsDBNull(4)
                ? null : reader.GetFieldValue<DateTimeOffset>(4);
            var matched = new HashSet<string>(StringComparer.Ordinal);
            if (wanted.Contains(reader.GetString(0)))
                matched.Add(reader.GetString(0));
            if (wanted.Contains(reader.GetString(1)))
                matched.Add(reader.GetString(1));
            if (byKey.TryGetValue(Convert.ToHexString(reader.GetFieldValue<byte[]>(2)), out string? viaKey))
                matched.Add(viaKey);
            foreach (string address in matched)
                known[address] = known.TryGetValue(address, out DateTimeOffset? earlier) && (seen is null || earlier > seen)
                    ? earlier : seen;
        }

        return known;
    }

    internal enum EnqueueResultType { Skipped, Enqueued, PageLimit }

    /// <summary>Represents one work item a queueing is about to write.</summary>
    /// <param name="Id">The item's new id.</param>
    /// <param name="Step">The step's key.</param>
    /// <param name="HostKey">The host the item waits for.</param>
    /// <param name="Lane">The host's lane.</param>
    /// <param name="Plan">The resolved plan as JSON.</param>
    /// <param name="Target">The address, or the capture's id for processing.</param>
    /// <param name="Payload">The payload as JSON, or null.</param>
    /// <param name="Priority">The claim priority.</param>
    private sealed record WorkRow(Guid Id, string Step, string HostKey, string Lane, string Plan, string Target, string? Payload, short Priority);

    /// <summary>Reports to a <see cref="QueueAsync"/> caller whether the call inserted a run or reused one.</summary>
    internal sealed class QueueOutcome
    {
        /// <summary>Gets or sets whether the call inserted a new run row; false for a run already active.</summary>
        internal bool IsCreated { get; set; }

        /// <summary>Gets or sets whether the call inserted a failed run, with no adapter or catalog.</summary>
        internal bool HasFailed { get; set; }
    }
}
