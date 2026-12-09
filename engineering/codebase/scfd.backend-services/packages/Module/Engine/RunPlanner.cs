using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;

/// <summary>Freezes adapters and seeds the durable frontier in the queue transaction.</summary>
internal static class RunPlanner
{
    internal static async Task<Result<Guid>> QueueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PipelineModel pipeline,
        PostSourceModel source,
        IReadOnlyList<ISourceAdapter> adapters,
        IServiceProvider services,
        WorkType kind,
        DateTimeOffset now,
        Guid? scheduleId,
        DateTimeOffset? scheduledFor,
        CancellationToken ct,
        QueueOutcome? outcome = null)
    {
        await using (NpgsqlCommand gate = connection.Command(transaction,
            "SELECT status FROM scfd.pipelines WHERE id = @id FOR UPDATE", ("id", pipeline.Id)))
        {
            if (await gate.ExecuteScalarAsync(ct) is not "active")
                return Result<Guid>.Fail(AppErrorFactory.Conflict("The pipeline is not active."));
        }

        if (!source.IsTurnedOn)
            return Result<Guid>.Fail(PostSourceCatalogConstants.TurnedOff());
        if (source.Status != PostSourceStatus.Active || source.Permission is not (PostSourcePermission.Open or PostSourcePermission.Granted))
            return Result<Guid>.Fail(AppErrorFactory.Forbidden("The source is not available for fetching."));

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

        ISourceAdapter? adapter = adapters.LastOrDefault(candidate => candidate.CanServe(source));
        AdapterDescriptor descriptor = adapter?.Describe(source) ?? new AdapterDescriptor { Steps = [], Plans = new Dictionary<WorkType, IReadOnlyList<string>>() };

        if (PostSourceAddress.Resolve(source, descriptor) is null)
            return Result<Guid>.Fail(AppErrorFactory.Validation("The adapter's source address is invalid."));

        var steps = StageSteps(descriptor, kind);
        if (kind == WorkType.PostContentProcessing)
            descriptor = descriptor with
            {
                Steps = [.. descriptor.Steps, new StepDescriptor { Key = PostgresProcessingRepository.Step, RoleType = StepRoleType.Extract }],
            };
        var catalog = kind == WorkType.PostPreviewCapture ? DiscoverySection(adapter, source, pipeline.Scope) : null;
        bool available = steps.Count > 0 && (kind != WorkType.PostPreviewCapture || catalog is not null);

        // A scheduled Post FollowUp Capture slot with nothing due queues no run, so a 15 s cadence does not fill a pipeline's run lists with
        // no_items runs; the scheduler passes the slot without stamping it. A Post FollowUp Capture that fails at queue time still records its
        // failure, and a manual Post FollowUp Capture still records no_items.
        if (kind == WorkType.PostFollowUpCapture && scheduleId is not null && available
            && !await PostgresDiscoveryRepository.HasAnyDueAsync(connection, transaction, pipeline, source, now, ct))
            return Result<Guid>.Fail(AppErrorFactory.Conflict("Nothing is due to collect."));
        // A scheduled Post Content Processing slot with no reading to process passes the same way; a run started by hand still
        // records no_items.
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
        // A full or new walk ends at the catalog's end, a page with nothing new, or its byte and time budgets, so the pipeline's
        // request budget does not cut it; a Post FollowUp Capture run's requests follow its batch, so the pipeline's request budget does not bind
        // it either. The engine's own request default still bounds both.
        bool wholeWalk = stage?.WalkType is DiscoveryWalkType.Full or DiscoveryWalkType.New;
        var limits = kind switch
        {
            WorkType.PostPreviewCapture => pipeline.Limits with { MaxPages = null, MaxRequests = wholeWalk ? null : pipeline.Limits.MaxRequests },
            WorkType.PostFollowUpCapture => pipeline.Limits with { MaxItems = stage!.BatchSize, MaxRequests = null },
            _ => pipeline.Limits,
        };
        if (adapter is IPostSourceRunLimitsResolver resolver)
            limits = resolver.ResolveRunLimits(source, limits, kind);

        if (RegistrationRules.ValidateLimits(limits) is { } limitError)
            return Result<Guid>.Fail(limitError);

        var frozen = new FrozenRun(pipeline with { Limits = limits }, source, adapter?.Key ?? "unavailable", descriptor)
        {
            Type = kind, Stage = stage,
            CatalogEntry = kind == WorkType.PostPreviewCapture && initialTarget is not null ? PostgresDiscoveryRepository.Address(initialTarget) : null,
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
        if (outcome is not null)
        {
            outcome.IsCreated = inserted == 1;
            outcome.HasFailed = inserted == 1 && !available;
        }

        await using (NpgsqlCommand actual = connection.Command(transaction,
            "SELECT id FROM scfd.runs WHERE pipeline_id=@pipeline AND type=@kind AND scheduled_for=@slot",
            ("pipeline", pipeline.Id), ("kind", SnakeCaseEnum<WorkType>.ToText(kind)), ("slot", scheduledFor ?? now)))
        {
            runId = (Guid)(await actual.ExecuteScalarAsync(ct))!;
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
            var links = new List<(Guid Id, string Url, string ExternalKey)>();
            await using (NpgsqlCommand known = connection.Command(transaction,
                """
                SELECT l.id,l.url,l.external_key FROM scfd.post_links l LEFT JOIN scfd.link_schedule s ON s.link_id=l.id
                WHERE l.post_source_id=@source AND l.retired_at IS NULL
                  AND (@refresh OR s.next_check_at IS NULL OR s.next_check_at<=@now)
                  AND l.check_capability <> 'none'
                ORDER BY s.next_check_at NULLS FIRST,l.id LIMIT @limit
                """, ("source", source.Id), ("refresh", kind == WorkType.Refresh),
                ("now", now), ("limit", pipeline.Limits.MaxProbes ?? pipeline.Limits.MaxItems ?? 2000)))
            {
                await using NpgsqlDataReader reader = await known.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                    links.Add((reader.GetGuid(0), reader.GetString(1), reader.GetString(2)));
            }

            foreach ((Guid linkId, string url, string externalKey) in links)
            {
                if (!IsInScope(url, source, pipeline.Scope, descriptor))
                    continue;

                await EnqueueAsync(connection, transaction, frozen, runId,
                    new StepTarget { StepKey = steps[0], Target = url, Payload = JsonSerializer.SerializeToElement(new { linkId, externalKey }) }, now, ct);
            }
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

    internal static PostSourceSectionDefinition? DiscoverySection(ISourceAdapter? adapter, PostSourceModel source, PipelineScope scope)
    {
        if (adapter is not IPostSourceSectionCatalog registry || scope.Parameters.Count != 0)
            return null;

        var descriptor = adapter.Describe(source);
        var sections = registry.Sections(source).Where(section => IsInScope(section.Url, source, scope, descriptor)).ToArray();

        if (scope.Url is null)
            return sections.Length == 1 ? sections[0] : null;

        var (key, _) = RegistrationRules.CanonicalScopeKey(new PipelineScope { Url = scope.Url });
        return key is null ? null : sections.FirstOrDefault(section =>
            RegistrationRules.CanonicalScopeKey(new PipelineScope { Url = section.Url }).ScopeKey == key);
    }

    /// <summary>Returns where a run starts when neither the catalog, the pipeline nor the adapter names a page: the source's address, or its sitemap.</summary>
    private static string DefaultTarget(PostSourceModel source, bool isSitemap) =>
        source.Url is not { } url ? string.Empty : isSitemap ? new Uri(url, "/sitemap.xml").AbsoluteUri : url.AbsoluteUri;

    internal static bool IsInScope(string target, PostSourceModel source, PipelineScope scope, AdapterDescriptor? descriptor = null)
    {
        if (PostSourceAddress.Resolve(source, descriptor) is not { } address
            || !Uri.TryCreate(target, UriKind.Absolute, out Uri? uri) || !address.HasOrigin(uri))
            return false;
        if (Uri.TryCreate(scope.Url, UriKind.Absolute, out Uri? root))
            return address.HasOrigin(root) && uri.Scheme == root.Scheme && uri.Port == root.Port && scope.HasUrl(target);

        return !scope.IsRestrictedToPath && uri.IsDefaultPort;
    }

    internal static async Task<EnqueueResultType> EnqueueAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        Guid runId,
        StepTarget target,
        DateTimeOffset now,
        CancellationToken ct)
    {
        StepDescriptor? step = frozen.Adapter.Steps.SingleOrDefault(candidate => candidate.Key == target.StepKey);
        var postSourceAddress = PostSourceAddress.Resolve(frozen.PostSource, frozen.Adapter);

        if (step is null || postSourceAddress is null
            || (frozen.Type != WorkType.PostContentProcessing && !IsInScope(target.Target, frozen.PostSource, frozen.Pipeline.Scope, frozen.Adapter)))
            return EnqueueResultType.Skipped;

        frozen.Pipeline.Steps.TryGetValue(step.Key, out StepOverride? change);

        if (step.IsOptional && change?.IsEnabled != true)
            return EnqueueResultType.Skipped;

        string address = frozen.Type == WorkType.PostContentProcessing ? target.Target : PostgresDiscoveryRepository.Address(target.Target);
        if (frozen.Pipeline.Limits.MaxPages is { } pageLimit && PageSteps(frozen) is var pageSteps
            && pageSteps.Contains(step.Key, StringComparer.Ordinal))
        {
            // Admission runs under the run's row lock. Count the whole frontier, including work still queued.
            await using NpgsqlCommand count = connection.Command(transaction,
                """
                SELECT CASE WHEN EXISTS(SELECT 1 FROM scfd.work_item WHERE run_id=@run AND step=@step AND target=@target)
                    THEN -1 ELSE (SELECT count(*)::int FROM scfd.work_item WHERE run_id=@run AND step=ANY(@pages)) END
                """, ("run", runId), ("step", step.Key), ("target", address), ("pages", pageSteps));
            int admitted = (int)(await count.ExecuteScalarAsync(ct))!;

            if (admitted < 0)
                return EnqueueResultType.Skipped;
            if (admitted >= pageLimit)
                return EnqueueResultType.PageLimit;
        }
        StepCapabilityPolicy? policy = frozen.PostSource.CapabilityPolicy.Steps.GetValueOrDefault(step.Key);
        string lane = frozen.Type == WorkType.PostContentProcessing ? PostgresProcessingRepository.Step
            : change?.Lane ?? policy?.Lane ?? frozen.PostSource.CapabilityPolicy.Defaults?.Lane ?? step.Lane;
        // A Post Preview Capture or Post FollowUp Capture stage that sets its own gap, or fetches in parallel, paces its requests itself: the plan carries it,
        // so work already queued keeps the pacing it was queued with.
        StepRequirements requirements = frozen.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture
            && frozen.Stage is { } tuned && (tuned.GapMs is not null || tuned.Parallel > 1)
            ? step.Requires with { Pace = new() { Gap = tuned.GapMs is { } gapMs ? TimeSpan.FromMilliseconds(gapMs) : null } }
            : step.Requires;
        var plan = new ResolvedPlan { StepKey = step.Key, HostKey = postSourceAddress.HostKey, Lane = lane, Requirements = requirements };
        await connection.ExecuteAsync(transaction,
            "INSERT INTO scfd.host_state(host_key,next_allowed_at,updated_at) VALUES(@host,@now,@now) ON CONFLICT DO NOTHING", ct,
            ("host", plan.HostKey), ("now", now));
        await connection.ExecuteAsync(transaction,
            "INSERT INTO scfd.host_lane(host_key,lane) VALUES(@host,@lane) ON CONFLICT DO NOTHING", ct,
            ("host", plan.HostKey), ("lane", lane));
        int added = await connection.ExecuteAsync(transaction,
            """
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,lane,plan_ref,route,target,payload,
                priority,due_at,not_before,created_at)
            VALUES(@id,@run,@pipeline,@host,@step,@lane,@plan::jsonb,'static',@target,@payload::jsonb,@priority,@now,@now,@now)
            ON CONFLICT(run_id,step,target) DO NOTHING
            """, ct, ("id", Guid.CreateVersion7(now)), ("run", runId),
            ("pipeline", frozen.Pipeline.Id), ("host", plan.HostKey), ("step", step.Key), ("lane", lane),
            ("plan", StoreJson.Write(plan)), ("target", address),
            ("payload", target.Payload?.GetRawText()), ("priority", (short)(target.PriorityLevel ?? WorkPriorityLevel.Fresh)), ("now", now));

        return added == 0 ? EnqueueResultType.Skipped : EnqueueResultType.Enqueued;
    }

    /// <summary>Names the steps whose pages count against <see cref="PipelineLimits.MaxPages"/>.</summary>
    /// <remarks>A run whose plan reads listings counts its listing pages and the detail pages they admit alike, so the
    /// limit bounds every page it reads. Any other run, such as a refresh or a staged Post FollowUp Capture of saved listings, counts
    /// listing pages only.</remarks>
    internal static string[] PageSteps(FrozenRun frozen)
    {
        IReadOnlyList<string> plan = frozen.Adapter.Plans.GetValueOrDefault(frozen.Type) ?? [];
        bool readsListings = frozen.Adapter.Steps.Any(step => step.RoleType == StepRoleType.Enumerate && plan.Contains(step.Key));
        return [.. frozen.Adapter.Steps
            .Where(step => step.RoleType == StepRoleType.Enumerate || (readsListings && step.RoleType == StepRoleType.Detail))
            .Select(step => step.Key)];
    }

    /// <summary>Holds how long a known detail's last read counts as recent when no schedule of the run states a cadence.</summary>
    internal static readonly TimeSpan DefaultRecentRead = TimeSpan.FromHours(6);

    /// <summary>Orders a page result's follow-up targets for admission, so a run's page budget reaches new items first.</summary>
    /// <remarks>Groups: detail targets the container holds no link for yet; listing and every other non-detail target;
    /// known details not read within <see cref="RecentReadWindow"/>; known details read since. The first, second and
    /// fourth group keep the page's order; the third reads the least recently read first, never read first, and the
    /// page's order breaks a tie, so a long listing's stale items take turns across runs. Admission still stops at the
    /// page and item limits, so only what fits the budget is read. One set-based query reads the links of all detail
    /// targets of the result.</remarks>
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

    /// <summary>Gets how long ago a known detail may have been read for the run to count it as recent: the cadence of the
    /// run's own schedule row (the capture row when the run has none), else <see cref="DefaultRecentRead"/>.</summary>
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

    /// <summary>Reads, by address, the detail targets the source already holds a link for, with the newest moment such a link
    /// was seen alive; a suspect or gone link counts as known but never recently read.</summary>
    private static async Task<Dictionary<string, DateTimeOffset?>> ReadKnownDetailsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        FrozenRun frozen,
        string[] addresses,
        CancellationToken ct)
    {
        // The link's own url_key hashes its normalized URL as ModulePostBroker does; the key finds a link whose stored
        // external key differs from the address in form only.
        var byKey = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string address in addresses)
            byKey.TryAdd(Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(
                new UriBuilder(address) { Fragment = string.Empty }.Uri.AbsoluteUri))), address);
        var wanted = addresses.ToHashSet(StringComparer.Ordinal);
        var known = new Dictionary<string, DateTimeOffset?>(StringComparer.Ordinal);
        await using NpgsqlCommand command = connection.Command(transaction,
            """
            SELECT l.external_key,l.url,l.url_key,l.status,s.last_seen_at
            FROM scfd.post_links l LEFT JOIN scfd.link_schedule s ON s.link_id=l.id
            WHERE l.post_source_id=@source
              AND (l.external_key=ANY(@addresses) OR l.url_key=ANY(@keys))
            """, ("source", frozen.PostSource.Id), ("addresses", addresses),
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

    /// <summary>Reports to a <see cref="QueueAsync"/> caller whether the call inserted a run or reused one.</summary>
    internal sealed class QueueOutcome
    {
        /// <summary>Gets or sets whether the call inserted a new run row; false when it returned a run already active or failed.</summary>
        internal bool IsCreated { get; set; }

        /// <summary>Gets or sets whether the call inserted a run that failed at once, because no adapter offers the kind or the
        /// pipeline has no published catalog.</summary>
        internal bool HasFailed { get; set; }
    }
}
