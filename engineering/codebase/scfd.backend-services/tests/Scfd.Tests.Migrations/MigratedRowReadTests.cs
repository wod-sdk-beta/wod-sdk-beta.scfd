using System.Text;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Scfd.Persistence.Media.Repositories;
using Scfd.Tests.Shared;
using WoW.Two.Sdk.Beta.Be.Ai.Evals;
using WoW.Two.Sdk.Beta.Be.Ai.Module;
using WoW.Two.Sdk.Beta.Be.Ai.Prompts;
using WoW.Two.Sdk.Beta.Be.Ai.Providers;
using WoW.Two.Sdk.Beta.Be.Ai.Testing.Providers;
using WoW.Two.Sdk.Beta.Be.Data.Abstractions;
using WoW.Two.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;

namespace Scfd.Tests.Migrations;

/// <summary>Rows in the shape 066 left them, migrated to the latest schema and read back through the app's own brokers and
/// repositories, so a renamed column or document key the code cannot read fails here; then rolled back to that shape.
/// Rows are written by the app at the latest schema, and after the rollback to 066 take the old column names, keys and
/// values, each boolean set away from its default so that a lost one shows. A renamed column the app has no read of is
/// checked by SQL instead.</summary>
public sealed class MigratedRowReadTests : IAsyncLifetime
{
    private const int Before = 66;
    private static readonly string[] Renames = ["067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names"];
    private static readonly string[] Reverted = ["070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names"];
    private static readonly DateTimeOffset Stamp = new(2026, 2, 3, 4, 5, 6, TimeSpan.Zero);
    private const string StampText = "2026-02-03T04:05:06+00:00";

    private string connectionString = null!;
    private ServiceProvider? services;

    public async Task InitializeAsync() => connectionString = (await PostgresServer.SharedAsync()).NewDatabase("migrated_reads");

    public async Task DisposeAsync()
    {
        if (services is not null)
            await services.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
    }

    [Fact]
    public async Task ApplyPending_ShouldLeaveMigratedRowsReadableByTheApp_AndRollbackShouldRestoreTheOldShape()
    {
        var provider = await StartAsync(collection =>
        {
            collection.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
            collection.AddScfdFetching();
            collection.AddScfdEngine();
            collection.AddScfdSubjectReads();
        });
        var runner = provider.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);
        var database = provider.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        using var scope = provider.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var subjects = scope.ServiceProvider.GetRequiredService<ISubjectsBroker>();
        var search = new PostgresPostSearchRepository(database, scope.ServiceProvider.GetRequiredService<ListingFieldMaps>());
        var catalog = new PostgresPostSourceCatalogRepository(database, TimeProvider.System);
        var images = new PostgresPostSourceImagePolicyRepository(database);

        var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" })).ValueOrThrow();
        var source = (await registry.RegisterPostSourceAsync(new PostSourceRegistration
        {
            Family = PostSourceFamily.Site, Handle = "mstar.uz", Posture = PostSourcePosture.OwnFetch,
        })).ValueOrThrow();
        var pipeline = (await registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = source.Id, Scope = new PipelineScope { Url = "https://mstar.uz/sitemap.xml" },
            Schedules = [new ScheduleDeclaration { Kind = WorkKind.PostPreviewCapture, Mode = ScheduleMode.Manual, Stage = new() { BatchSize = 4 } }],
        })).ValueOrThrow();
        var subscription = (await delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = tenant.Id, PipelineId = pipeline.Id, Schema = PostEnvelopeConstants.Schema, Backfill = BackfillMode.None,
        })).ValueOrThrow();
        var run = (await runs.StartAsync(pipeline.Id, WorkKind.PostPreviewCapture)).ValueOrThrow();
        var post = (await posts.SaveCaptureAsync(source.Id, null, Capture("show"), Envelope())).ValueOrThrow().Post;
        var subjectId = await SeedSubjectAsync(post.Id);
        var snapshotId = Guid.CreateVersion7();
        await search.SaveSnapshotAsync(new SearchSnapshot(snapshotId, new PostSearchCriteria { SearchText = "fashion" }, new PostSearchMethod(default, "keyword", [], []),
                DateTimeOffset.UtcNow.AddDays(1), 10, false, 1), tenant.Id,
            [new SearchMatch(post.Id, post.Links[0].Id, post.Revision, post.Id, 1, null)], null, null, DateTimeOffset.UtcNow, CancellationToken.None);
        await catalog.SetAsync("ocharo.mstar", true, "operator", CancellationToken.None);
        (await KeywordSearchAsync(search)).Should().ContainSingle("the query finds the post before any rollback");

        (await runner.RollbackAsync(targetOrdinal: Before, CancellationToken.None)).ValueOrThrow().Should().Equal(Reverted);
        await ExecuteAsync($$$"""
            UPDATE scfd.tenants SET platform_credentials_allowed=true;
            UPDATE scfd.post_sources SET catalog_key='ocharo.mstar';
            UPDATE scfd.catalog_sources SET turned_on=false,changed_by='old-operator',changed_at='{{{StampText}}}';
            UPDATE scfd.pipelines SET pinned=true,scope=(replace(scope::text,'"isRestrictedToPath":','"restrictToPath":'))::jsonb
                || '{"restrictToPath":true}'::jsonb,step_overrides='{"detail":{"enabled":false}}';
            UPDATE scfd.schedules SET enabled=false,stage_options=(stage_options - 'isDisabled') || '{"disabled":true}'::jsonb;
            UPDATE scfd.runs SET frozen={{{Frozen("frozen")}}},cancellation_requested=true,enumeration_complete=true;
            UPDATE scfd.posts SET last_changed_at='{{{StampText}}}',verifiable=false;
            UPDATE scfd.post_links SET last_changed_at='{{{StampText}}}';
            UPDATE scfd.subscription_event SET payload=(payload - 'lastUpdatedAtUtc') || '{"lastChangedAtUtc":"{{{StampText}}}"}'::jsonb;
            UPDATE scfd.subject_occurrences SET predicted=(label='next');
            UPDATE scfd.subject_events SET payload=(replace(payload::text,'"isPredicted":','"predicted":'))::jsonb;
            UPDATE scfd.search_snapshots SET candidate_limit_reached=true;
            UPDATE scfd.source_image_policy SET post_presets='{s1,s3}';
            UPDATE scfd.taxonomy_nodes SET active=false,extension=true WHERE key='style-fashion';
            UPDATE scfd.captures SET logged_out=true;
            UPDATE scfd.link_schedule SET due=false;
            UPDATE scfd.retention_policies SET mandatory=true WHERE key='standard';
            UPDATE scfd.subscriptions SET wants_ai=true;
            INSERT INTO scfd.enumerations(id,post_source_id,run_id,kind,started_at,complete,guard_tripped)
            VALUES(gen_random_uuid(),'{{{source.Id}}}','{{{run.Id}}}','sitemap',now(),true,true);
            INSERT INTO scfd.subscription_selectors(subscription_id,version,selector,changed_by,created_at)
            VALUES('{{{subscription.Id}}}',1,'{}','old-operator',now());
            INSERT INTO scfd.post_tags(post_id,content_hash,revision,subject_type,timeframe,flags,status,created_at)
            VALUES('{{{post.Id}}}',decode(repeat('ab',32),'hex'),1,'event','past',
                '[{"field":"entityType","reason":"unsure","proposed":null}]','done',now());
            DELETE FROM scfd.post_work;
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before,explicit)
            VALUES('{{{post.Id}}}','post-tags',decode(repeat('ab',32),'hex'),now() - interval '1 minute',now() - interval '1 minute',true);
            """);
        var old = await DumpAsync("scfd");
        old.Should().Contain("\"turned_on\"").And.Contain("\"changed_by\"").And.Contain("\"last_changed_at\"").And.Contain("\"restrictToPath\"")
            .And.Contain("\"lastChangedAtUtc\"").And.Contain("\"predicted\"").And.Contain("\"entityType\"");

        (await runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(Renames);
        var migrated = await DumpAsync("scfd");

        // The renamed columns the app has no read of.
        SameJson(await ScalarAsync($$$"""
            SELECT jsonb_build_object(
                'captures.is_logged_out', (SELECT bool_and(is_logged_out) FROM scfd.captures),
                'enumerations.is_complete', (SELECT is_complete FROM scfd.enumerations),
                'enumerations.is_guard_tripped', (SELECT is_guard_tripped FROM scfd.enumerations),
                'link_schedule.is_due', (SELECT is_due FROM scfd.link_schedule),
                'posts.is_verifiable', (SELECT is_verifiable FROM scfd.posts),
                'post_links.last_updated_at', (SELECT last_updated_at='{{{StampText}}}' FROM scfd.post_links),
                'retention_policies.is_mandatory', (SELECT is_mandatory FROM scfd.retention_policies WHERE key='standard'),
                'runs.is_enumeration_complete', (SELECT is_enumeration_complete FROM scfd.runs),
                'subscription_selectors.updated_by', (SELECT updated_by FROM scfd.subscription_selectors),
                'subscriptions.is_ai_wanted', (SELECT is_ai_wanted FROM scfd.subscriptions),
                'taxonomy_nodes.is_extension', (SELECT is_extension FROM scfd.taxonomy_nodes WHERE key='style-fashion'))::text
            """), """
            {"captures.is_logged_out":true,"enumerations.is_complete":true,"enumerations.is_guard_tripped":true,
            "link_schedule.is_due":false,"posts.is_verifiable":false,"post_links.last_updated_at":true,
            "retention_policies.is_mandatory":true,"runs.is_enumeration_complete":true,
            "subscription_selectors.updated_by":"old-operator","subscriptions.is_ai_wanted":true,"taxonomy_nodes.is_extension":true}
            """);

        // Registry: tenants, post sources, pipelines and their schedules.
        (await registry.GetTenantAsync(tenant.Id)).ValueOrThrow().IsPlatformCredentialsAllowed.Should().BeTrue();
        (await registry.ListPostSourcesAsync()).ValueOrThrow().Single().IsTurnedOn.Should().BeFalse();
        var listed = (await registry.ListPipelinesAsync()).ValueOrThrow().Single();
        listed.IsPinned.Should().BeTrue();
        listed.Scope!.IsRestrictedToPath.Should().BeTrue();
        listed.Steps["detail"].IsEnabled.Should().BeFalse();
        listed.Schedules.Single().IsEnabled.Should().BeFalse();
        listed.Schedules.Single().Stage!.IsDisabled.Should().BeTrue();
        (await runs.GetAsync(run.Id)).ValueOrThrow().Status.Should().Be(run.Status);
        (await runs.ListAsync(pipeline.Id)).ValueOrThrow().Select(item => item.Id).Should().Equal(run.Id);

        // Catalog records, the image policy and the taxonomy.
        (await catalog.ListRecordsAsync(CancellationToken.None))["ocharo.mstar"].Should()
            .Be(new CatalogRecord("ocharo.mstar", false, Stamp, "old-operator"));
        (await catalog.OffKeysAsync(CancellationToken.None)).Should().Contain("ocharo.mstar");
        (await images.ReadAsync(CancellationToken.None)).Should().Equal("s1", "s3");
        (await PostgresPostTagsRepository.ReadTaxonomyAsync(database, CancellationToken.None)).Keys.Should()
            .NotContain("style-fashion").And.NotBeEmpty();

        // Post list and post reads.
        var one = (await posts.ListPostsAsync()).ValueOrThrow().Single();
        one.Id.Should().Be(post.Id);
        one.LastUpdatedAtUtc.Should().Be(Stamp);
        (await posts.GetPostAsync(post.Id)).ValueOrThrow().LastUpdatedAtUtc.Should().Be(Stamp);

        // Post search: the saved snapshot, then the keyword query and the page of evidence, which the source's catalog
        // entry gates. The entry is turned on for the two reads and off again.
        var snapshot = await search.ReadSnapshotAsync(snapshotId, tenant.Id, DateTimeOffset.UtcNow, CancellationToken.None);
        snapshot!.IsCandidateLimitReached.Should().BeTrue();
        (await KeywordSearchAsync(search)).Should().BeEmpty("the source's catalog entry is turned off");
        await ExecuteAsync("UPDATE scfd.catalog_sources SET is_turned_on=true");
        (await KeywordSearchAsync(search)).Select(match => match.PostId).Should().Equal(post.Id);
        var evidence = await search.ReadPageAsync(snapshot, 0, snapshot.LastPosition, CancellationToken.None);
        evidence.Single().Hit!.PostId.Should().Be(post.Id);
        await ExecuteAsync("UPDATE scfd.catalog_sources SET is_turned_on=false");

        // Delivered events.
        var pulled = (await delivery.PullAsync(subscription.Id)).ValueOrThrow().Data;
        pulled.Should().NotBeEmpty();
        pulled.Select(item => item.Data!.Value.GetProperty("lastUpdatedAtUtc").GetDateTimeOffset()).Should().OnlyContain(at => at == Stamp);

        // Subjects: the timeline, the search and the change feed.
        var timeline = (await subjects.GetAsync(subjectId)).ValueOrThrow();
        timeline.Years.SelectMany(year => year.Occurrences).ToDictionary(item => item.Label, item => item.IsPredicted).Should()
            .BeEquivalentTo(new Dictionary<string, bool> { ["first"] = false, ["next"] = true });
        (await subjects.SearchAsync("Tashkent Fashion Week", SubjectType.Event)).ValueOrThrow().Select(item => item.Id).Should().Equal(subjectId);
        (await subjects.ListPostsAsync(subjectId)).ValueOrThrow().Data.Should().ContainSingle();
        var changes = (await subjects.PullEventsAsync()).ValueOrThrow().Data;
        changes.Single(item => item.Type == SubjectEventType.OccurrenceConfirmed).Occurrence!.IsPredicted.Should().BeFalse();
        changes.Single(item => item.Type == SubjectEventType.OccurrenceConfirmed).Previous!.IsPredicted.Should().BeTrue();
        changes.Where(item => item.Type == SubjectEventType.OccurrencePredicted).Should().HaveCount(2)
            .And.OnlyContain(item => item.Occurrence!.IsPredicted);

        // Stored tag flags count under subjectType.
        var report = await PostgresPostTagsRepository.CountAsync(database, DateTimeOffset.UtcNow.AddDays(-1), CancellationToken.None);
        report.Flags.Select(flag => (flag.Field, flag.Count)).Should().Equal(("subjectType", 1L));

        (await DumpAsync("scfd")).Should().Be(migrated, "the reads write nothing");
        (await runner.RollbackAsync(targetOrdinal: Before, CancellationToken.None)).ValueOrThrow().Should().Equal(Reverted);
        (await DumpAsync("scfd")).Should().Be(old);

        // The reads that claim work write, so they follow the rollback check.
        (await runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(Renames);
        (await PostgresPostTagsRepository.ClaimAsync(database, "test", DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1), 10, CancellationToken.None))
            .Single().IsExplicit.Should().BeTrue();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        // With the catalog entry on, only the run's migrated cancellation request refuses the claim.
        await ExecuteAsync("UPDATE scfd.catalog_sources SET is_turned_on=true");
        (await engine.ClaimAsync(ScfdEngine.ClaimPool.Shared, CancellationToken.None)).Should().BeNull("the run's cancellation is requested");
        await ExecuteAsync("UPDATE scfd.runs SET is_cancellation_requested=false");
        var claim = await engine.ClaimAsync(ScfdEngine.ClaimPool.Shared, CancellationToken.None);
        var frozen = claim!.Frozen;
        frozen.Pipeline.IsPinned.Should().BeTrue();
        frozen.Pipeline.Scope!.IsRestrictedToPath.Should().BeTrue();
        frozen.Pipeline.Schedules.Single().IsEnabled.Should().BeFalse();
        frozen.Pipeline.Schedules.Single().Stage!.IsDisabled.Should().BeTrue();
        frozen.Pipeline.Steps["detail"].IsEnabled.Should().BeFalse();
        frozen.Stage!.IsDisabled.Should().BeTrue();
        frozen.Adapter.Steps[0].IsOptional.Should().BeTrue();
        frozen.PostSource.IsTurnedOn.Should().BeFalse();
        frozen.PostSource.IsAiAllowed.Should().BeTrue();
    }

    [Fact]
    public async Task ApplyPending_ShouldLeaveMigratedTaggingEvalsReadableByTheAiModule_AndRollbackShouldRestoreTheOldShape()
    {
        var caller = new ScriptedAiModelCaller(TimeProvider.System);
        var provider = await StartAsync(collection =>
        {
            collection.AddAi().Configure(options =>
            {
                options.ConnectionString = connectionString;
                options.RetriesPerModel = 0;
                options.RetryDelay = TimeSpan.Zero;
            });
            collection.AddAiEvalWorker();
            collection.AddSingleton<IAiModelCaller>(caller);
        });
        (await provider.GetRequiredService<IMigrationSetRegistry>().GetRunner(AiModuleConstants.MigrationSetName)
            .ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow();
        var runner = provider.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);
        using var scope = provider.CreateScope();
        var prompts = scope.ServiceProvider.GetRequiredService<IPromptsBroker>();
        var evals = scope.ServiceProvider.GetRequiredService<IEvalsBroker>();
        const string expected = """{"subjectType":"event","flags":[{"field":"subjectType"}]}""";
        const string answer = """{"subjectType":"none","flags":[{"field":"subjectType"}]}""";
        const string schema = """
            {"type":"object","additionalProperties":false,"required":["subjectType","flags"],"properties":{"subjectType":{"type":"string"},
            "flags":{"type":"array","items":{"type":"object","additionalProperties":false,"required":["field"],"properties":{"field":{"type":"string"}}}}}}
            """;
        (await prompts.PutUseCaseAsync(new UseCaseModel
        {
            Key = PostTagsConstants.UseCase, PromptMode = PromptMode.Versioned, OutputSchema = schema, KeepOutputs = true,
        })).ValueOrThrow();
        (await prompts.SavePromptAsync(new PromptDraft
        {
            UseCase = PostTagsConstants.UseCase, SystemTemplate = "Tag.", UserTemplate = "{{title}}", By = "test",
        })).ValueOrThrow();
        (await evals.PutSetAsync(new EvalSetModel
        {
            Key = "tags", UseCase = PostTagsConstants.UseCase, ScoreFields = ["subjectType"], SevereMisses = ["subjectType:event>none"],
        })).ValueOrThrow();
        var item = (await evals.AddItemAsync(new EvalItemDraft
        {
            Set = "tags", Input = new Dictionary<string, string?> { ["title"] = "Show" }, Expected = expected, LabelledBy = "test",
        })).ValueOrThrow();
        caller.Enqueue(ScriptedAiModelCaller.Answer(answer));
        var done = (await evals.RunAsync(new EvalRunRequest { Set = "tags", Model = "anthropic/claude-haiku-4-5" })).ValueOrThrow();
        var queued = (await evals.QueueAsync(new EvalMatrixRequest { Set = "tags", Models = ["anthropic/claude-haiku-4-5"], Fresh = true }))
            .ValueOrThrow();

        (await runner.RollbackAsync(targetOrdinal: Before, CancellationToken.None)).ValueOrThrow().Should().Equal(Reverted);
        await ExecuteAsync("""
            UPDATE ai.ai_eval_sets SET score_fields=replace(score_fields::text,'subjectType','entityType')::text[],
                severe_misses=replace(severe_misses::text,'subjectType','entityType')::text[];
            UPDATE ai.ai_eval_items SET expected=replace(expected::text,'subjectType','entityType')::jsonb;
            UPDATE ai.ai_eval_batches SET score_fields=replace(score_fields::text,'subjectType','entityType')::text[],
                severe_misses=replace(severe_misses::text,'subjectType','entityType')::text[];
            UPDATE ai.ai_eval_batch_items SET expected=replace(expected::text,'subjectType','entityType')::jsonb;
            UPDATE ai.ai_eval_scores SET expected=replace(expected::text,'subjectType','entityType')::jsonb,
                answer=replace(answer::text,'subjectType','entityType')::jsonb || '{"flags":[{"field":"entityType"}]}',
                misses=replace(misses::text,'subjectType','entityType')::text[];
            """);
        var old = await DumpAsync("ai");
        old.Should().Contain("entityType:event>none");

        (await runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(Renames);
        var migrated = await DumpAsync("ai");

        var set = (await evals.GetSetAsync("tags")).ValueOrThrow();
        set.ScoreFields.Should().Equal("subjectType");
        set.SevereMisses.Should().Equal("subjectType:event>none");
        (await evals.ListSetsAsync()).ValueOrThrow().Single().ScoreFields.Should().Equal("subjectType");
        SameJson((await evals.GetItemAsync(item.Id)).ValueOrThrow().Expected, expected);
        SameJson((await evals.ListItemsAsync("tags")).ValueOrThrow().Single().Expected, expected);
        var scored = (await evals.ReportAsync("tags", [done.Id], true)).ValueOrThrow().Items.Single();
        SameJson(scored.Expected!, expected);
        SameJson(scored.Answer!, answer);
        scored.Misses.Should().Equal("subjectType:event>none");

        (await DumpAsync("ai")).Should().Be(migrated, "the reads write nothing");
        (await runner.RollbackAsync(targetOrdinal: Before, CancellationToken.None)).ValueOrThrow().Should().Equal(Reverted);
        (await DumpAsync("ai")).Should().Be(old);

        // The queued run reads what its batch pinned: the scoring rules and the expected answer.
        (await runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(Renames);
        caller.Enqueue(ScriptedAiModelCaller.Answer(answer));
        var runId = queued.Runs.Single().Id;
        var workers = provider.GetServices<IHostedService>().ToList();
        foreach (var worker in workers)
            await worker.StartAsync(CancellationToken.None);
        var finished = (await evals.GetRunAsync(runId)).ValueOrThrow();
        for (var wait = 0; wait < 300 && finished.Status is EvalRunStatus.Queued or EvalRunStatus.Running; wait++)
        {
            await Task.Delay(100);
            using var fresh = provider.CreateScope();
            finished = (await fresh.ServiceProvider.GetRequiredService<IEvalsBroker>().GetRunAsync(runId)).ValueOrThrow();
        }
        foreach (var worker in workers)
            await worker.StopAsync(CancellationToken.None);

        finished.Status.Should().Be(EvalRunStatus.Succeeded, finished.Error);
        var pinned = (await evals.ReportAsync("tags", [runId], true)).ValueOrThrow().Items.Single();
        SameJson(pinned.Expected!, expected);
        pinned.Misses.Should().Equal("subjectType:event>none");
        pinned.Severe.Should().BeTrue();
    }

    /// <summary>Composes the module over this test's database and migrates it to the latest migration.</summary>
    private async Task<ServiceProvider> StartAsync(Action<IServiceCollection> compose)
    {
        var collection = new ServiceCollection().AddLogging();
        collection.AddScfd().Configure(options => options.ConnectionString = connectionString);
        collection.Configure<MigrationOptions>(ScfdModuleConstants.MigrationSetName, options => options.AllowRollback = true);
        compose(collection);
        services = collection.BuildServiceProvider();
        await services.MigrateScfdOnStartupAsync("test");

        return services;
    }

    private async Task<Guid> SeedSubjectAsync(Guid postId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var seen = DateTimeOffset.UtcNow;
        var subject = new SubjectRow
        {
            Id = Guid.CreateVersion7(), SubjectType = SubjectJson.Wire(SubjectType.Event), Name = "Tashkent Fashion Week",
            NameKey = SubjectNames.Key("Tashkent Fashion Week"), PrimaryDomain = "style-fashion", Status = "active",
            Cadence = SubjectJson.Wire(Cadence.Unknown), CadenceConfidence = 0, FirstSeenAt = seen, LastSeenAt = seen, IsNew = true,
        };
        OccurrenceRow Occurrence(string label, DateOnly starts) => new()
        {
            Id = Guid.CreateVersion7(), SubjectId = subject.Id, Label = label, Starts = starts, Precision = "day", Certainty = "estimated",
            IsPredicted = true, Status = "scheduled", IsNew = true,
        };
        List<OccurrenceRow> rows = [Occurrence("first", new DateOnly(2026, 12, 12)), Occurrence("next", new DateOnly(2027, 12, 12))];
        var events = SubjectEventLog.Diff(null, subject, rows, postId, seen);
        var predicted = SubjectEventLog.Take(subject, rows);
        rows[0].IsPredicted = false;
        rows[0].Certainty = "stated";
        events.AddRange(SubjectEventLog.Diff(predicted, subject, rows, postId, seen));
        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, subject, seen, CancellationToken.None);
        await PostgresSubjectRepository.SaveOccurrencesAsync(connection, transaction, rows, seen, CancellationToken.None);
        await using (var relation = new NpgsqlCommand("""
            INSERT INTO scfd.subject_relations(post_id,subject_id,content_hash,use_case,occurrence_id,role,changes,confidence,created_at,updated_at)
            VALUES(@post,@subject,decode(repeat('ab',32),'hex'),'extract-event',@occurrence,'announcement','{}',1,now(),now())
            """, connection, transaction))
        {
            relation.Parameters.AddWithValue("post", postId);
            relation.Parameters.AddWithValue("subject", subject.Id);
            relation.Parameters.AddWithValue("occurrence", rows[0].Id);
            await relation.ExecuteNonQueryAsync();
        }
        await SubjectEventLog.AppendAsync(connection, transaction, events, CancellationToken.None);
        await transaction.CommitAsync();

        return subject.Id;
    }

    /// <summary>Builds the SQL that gives a run's frozen settings the keys and values the code wrote before 069.</summary>
    private static string Frozen(string column)
    {
        var sql = $"{column}::text";
        foreach (var (now, before) in new[]
                 {
                     ("isPinned", "pinned"), ("isRestrictedToPath", "restrictToPath"), ("isEnabled", "enabled"), ("isDisabled", "disabled"),
                     ("isOptional", "optional"), ("isTurnedOn", "turnedOn"), ("isAiAllowed", "aiAllowed"),
                 })
            sql = $"replace({sql},'\"{now}\":','\"{before}\":')";
        // A run frozen without modelProcessing reads its AI switch from this key alone.
        sql = $"({sql}::jsonb #- '{{postSource,modelProcessing}}')";
        sql = $"jsonb_set({sql},'{{pipeline,steps}}','{{\"detail\":{{\"enabled\":false}}}}')";
        foreach (var (path, value) in new[]
                 {
                     ("pipeline,pinned", "true"), ("pipeline,scope,restrictToPath", "true"), ("pipeline,schedules,0,enabled", "false"),
                     ("pipeline,schedules,0,stage,disabled", "true"), ("stage,disabled", "true"), ("adapter,steps,0,optional", "true"),
                     ("postSource,turnedOn", "false"), ("postSource,aiAllowed", "true"),
                 })
            sql = $"jsonb_set({sql},'{{{path}}}','{value}')";

        return sql;
    }

    private static Task<IReadOnlyList<SearchMatch>> KeywordSearchAsync(PostgresPostSearchRepository search) =>
        search.SearchKeywordsAsync(new PostSearchCriteria { SearchText = "fashion" }, false, true, null, CancellationToken.None);

    private static Capture Capture(string key) => new()
    {
        ExternalKey = key, Url = $"https://mstar.uz/{key}", RequestUrl = $"https://mstar.uz/{key}", FinalUrl = $"https://mstar.uz/{key}",
        CapturedAtUtc = DateTimeOffset.UtcNow, Body = Encoding.UTF8.GetBytes("Fashion week"), ContentProjection = "Fashion week",
        HttpStatus = 200, ContentType = "text/html",
    };

    private static PostEnvelope Envelope() => new()
    {
        Kind = PostKind.Event, Title = "Fashion week", Text = "Fashion week opens in Tashkent.", Language = new PostLanguage { Code = "en" },
        Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
    };

    private static void SameJson(string actual, string expected) =>
        JsonNode.DeepEquals(JsonNode.Parse(actual), JsonNode.Parse(expected)).Should().BeTrue($"{actual} should read as {expected}");

    /// <summary>Writes every row of a schema as JSON, column names included, leaving out the migrations' own records.</summary>
    private async Task<string> DumpAsync(string schema)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var tables = new List<string>();
        await using (var command = new NpgsqlCommand("""
            SELECT format('%I.%I',n.nspname,c.relname) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace
            WHERE n.nspname=@schema AND c.relkind IN ('r','p') AND NOT c.relispartition
                AND c.relname NOT LIKE '%\_rewrites' AND c.relname NOT LIKE '%migration\_history%' ORDER BY 1
            """, connection))
        {
            command.Parameters.AddWithValue("schema", schema);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                tables.Add(reader.GetString(0));
        }

        var dump = new StringBuilder();
        foreach (var table in tables)
        {
            await using var command = new NpgsqlCommand($"SELECT to_jsonb(t)::text FROM {table} t ORDER BY 1", connection);
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                dump.Append(table).Append(' ').AppendLine(reader.GetString(0));
        }

        return dump.ToString();
    }

    private async Task<string> ScalarAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        return (string)(await command.ExecuteScalarAsync())!;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
