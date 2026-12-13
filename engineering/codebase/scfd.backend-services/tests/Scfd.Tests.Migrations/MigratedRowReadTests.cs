using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using Scfd.Persistence.Media.Repositories;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Ai.Evals;
using WoD.Sdk.Beta.Be.Ai.Module;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace Scfd.Tests.Migrations;

/// <summary>Rows in the shape 066 left, migrated to the latest schema, read through the app and rolled back.</summary>
public sealed class MigratedRowReadTests : IAsyncLifetime
{
    private const int Before = 66;
    private static readonly string[] Renames = ["067-flag-and-update-names", "068-subject-type-values", "069-predicate-and-update-keys", "070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required", "077-post-publisher-logo", "078-publisher-registration-flag", "079-source-asset-uuid-v7", "080-enum-member-names", "081-post-source-shape", "082-drop-source-check-policy", "083-wod-schema-ids", "084-run-change-notify", "085-post-publisher-logo-required", "086-content-source-categories", "087-content-source-category-member-identity", "088-entity-updates"];
    private static readonly string[] Reverted = ["088-entity-updates", "087-content-source-category-member-identity", "086-content-source-categories", "085-post-publisher-logo-required", "084-run-change-notify", "083-wod-schema-ids", "082-drop-source-check-policy", "081-post-source-shape", "080-enum-member-names", "079-source-asset-uuid-v7", "078-publisher-registration-flag", "077-post-publisher-logo", "076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names", "069-predicate-and-update-keys", "068-subject-type-values", "067-flag-and-update-names"];
    private static readonly DateTimeOffset Stamp = new(2026, 2, 3, 4, 5, 6, TimeSpan.Zero);
    private const string StampText = "2026-02-03T04:05:06+00:00";

    private string connectionString = null!;
    private ServiceProvider? services;

    public async Task InitializeAsync()
    {
        connectionString = (await PostgresServer.SharedAsync()).NewDatabase("migrated_reads");
    }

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
        var source = (await registry.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("mstar.uz", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("mstar.uz") },
        })).ValueOrThrow();
        var pipeline = (await registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = source.Id, Scope = new PipelineScope { Url = "https://mstar.uz/sitemap.xml" },
            Schedules = [new ScheduleDeclaration { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 4 } }],
        })).ValueOrThrow();
        var subscription = (await delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = tenant.Id, PipelineId = pipeline.Id, Schema = PostEnvelopeConstants.Schema, BackfillModeType = BackfillModeType.None,
        })).ValueOrThrow();
        var run = (await runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture)).ValueOrThrow();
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
        // The migrations made the enum types the data source read before they existed.
        await database.ReloadTypesAsync(CancellationToken.None);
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

        // Post search: the saved snapshot, then the keyword query and the evidence page, which the catalog entry gates.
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
        // The migrations made the enum types the data source read before they existed.
        await database.ReloadTypesAsync(CancellationToken.None);
        (await PostgresPostTagsRepository.ClaimAsync(database, "test", DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1), 10, CancellationToken.None))
            .Single().IsExplicit.Should().BeTrue();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        // With the catalog entry on, only the run's migrated cancellation request refuses the claim.
        await ExecuteAsync("UPDATE scfd.catalog_sources SET is_turned_on=true");
        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().BeNull("the run's cancellation is requested");
        await ExecuteAsync("UPDATE scfd.runs SET is_cancellation_requested=false");
        var claim = await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None);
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
    public async Task ApplyPending_ShouldRenameWhat070To072Name_ForTheAppsReads_AndRollbackShouldRevertOnlyTheRecordedNames()
    {
        string[] applied = ["070-stored-predicate-and-update-names", "071-post-update-and-result-names", "072-saved-reading-listing-names", "073-drop-link-reading-ai", "074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required", "077-post-publisher-logo", "078-publisher-registration-flag", "079-source-asset-uuid-v7", "080-enum-member-names", "081-post-source-shape", "082-drop-source-check-policy", "083-wod-schema-ids", "084-run-change-notify", "085-post-publisher-logo-required", "086-content-source-categories", "087-content-source-category-member-identity", "088-entity-updates"];
        string[] reverted = ["088-entity-updates", "087-content-source-category-member-identity", "086-content-source-categories", "085-post-publisher-logo-required", "084-run-change-notify", "083-wod-schema-ids", "082-drop-source-check-policy", "081-post-source-shape", "080-enum-member-names", "079-source-asset-uuid-v7", "078-publisher-registration-flag", "077-post-publisher-logo", "076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names", "073-drop-link-reading-ai", "072-saved-reading-listing-names", "071-post-update-and-result-names", "070-stored-predicate-and-update-names"];
        var provider = await StartAsync(collection =>
        {
            collection.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery().AddScfdPostSources();
            collection.AddScfdFetching();
            collection.AddScfdEngine();
            collection.AddScfdSubjectReads();
        });
        var runner = provider.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);
        using var scope = provider.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var subjects = scope.ServiceProvider.GetRequiredService<ISubjectsBroker>();
        var overview = scope.ServiceProvider.GetRequiredService<IPostSourceOverviewBroker>();
        var processing = scope.ServiceProvider.GetRequiredService<IPostProcessingBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();

        var source = (await registry.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("mstar.uz", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("mstar.uz") },
        })).ValueOrThrow();
        var pipeline = (await registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = source.Id, Scope = new PipelineScope { Url = "https://mstar.uz/sitemap.xml" },
            Schedules = [new ScheduleDeclaration { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 4 } }],
        })).ValueOrThrow();
        var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" })).ValueOrThrow();
        var subscription = (await delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = tenant.Id, PipelineId = pipeline.Id, Schema = PostEnvelopeConstants.EventSchema, BackfillModeType = BackfillModeType.None,
        })).ValueOrThrow();
        var run = (await runs.StartAsync(pipeline.Id, WorkType.PostPreviewCapture)).ValueOrThrow();
        var post = (await posts.SaveCaptureAsync(source.Id, null, Capture("show"), NamedEnvelope("Fashion week"))).ValueOrThrow().Post;
        await posts.SaveCaptureAsync(source.Id, null, Capture("show", "Fashion week moved"), NamedEnvelope("Fashion week moved"));
        var subjectId = await SeedSubjectAsync(post.Id);
        // The first claim plans the run, which writes the work item and its plan.
        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().NotBeNull();
        await ExecuteAsync("""
            UPDATE scfd.work_item SET state='queued',lease_owner=NULL,lease_until=NULL,attempts=0,
                plan_ref=jsonb_set(plan_ref,'{requirements,shouldQueueAtHostPace}','true');
            DELETE FROM scfd.step_attempts;
            UPDATE scfd.host_state SET next_allowed_at=now() - interval '1 minute';
            UPDATE scfd.runs SET frozen=jsonb_set(frozen,'{adapter,steps,0,requires,shouldQueueAtHostPace}','true');
            UPDATE scfd.subject_relations SET role_type='update',updates='{dates,place}';
            UPDATE scfd.subject_events SET type='occurrence.updated',payload=payload || '{"updates":["status"]}'
            WHERE type='occurrence.confirmed';
            """);
        await SeedResultsAsync(post.Links[0].Id, run.Id);
        var revisions = (await overview.ListPostRevisionsAsync(post.Id)).ValueOrThrow();
        revisions.SelectMany(revision => revision.UpdatedFields).Should().NotBeEmpty();
        var latest = await DocumentsAsync();

        // The rows keep their new keys through this rollback, which has recorded none; they take the old ones here.
        (await runner.RollbackAsync(targetOrdinal: 69, CancellationToken.None)).ValueOrThrow().Should().Equal(reverted);
        await ExecuteAsync($$$"""
            UPDATE scfd.posts SET base={{{OldNames("base")}}};
            UPDATE scfd.link_readings SET fields={{{OldNames("fields")}}};
            UPDATE scfd.subscription_event SET payload={{{OldNames("payload")}}};
            UPDATE scfd.runs SET frozen={{{OldNames("frozen")}}};
            UPDATE scfd.work_item SET plan_ref={{{OldNames("plan_ref")}}};
            UPDATE scfd.subject_events SET type=replace(type,'.updated','.changed'),payload={{{OldNames("payload")}}};
            UPDATE scfd.processing_results SET result={{{OldNames("result")}}}
            WHERE processor IN ('rental-terms@2','saved-reading@1');
            """);
        var old = await DocumentsAsync();
        old.Should().Contain("\"mixed\":").And.Contain("\"negotiable\":").And.Contain("\"present\":").And.Contain("\"verified\":")
            .And.Contain("\"yearInferred\":").And.Contain("\"queueAtHostPace\":").And.Contain("occurrence.changed")
            .And.Contain("\"fromCache\":").And.Contain("\"inputTruncated\":").And.Contain("\"priced\":").And.NotContain("\"isMixed\":");
        (await ScalarAsync(Names)).Should().Be(
            "ck_subject_relations_changes,post_revisions.changed,subject_relations.changes,subject_relations_changes_not_null");

        (await runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(applied);
        (await DocumentsAsync()).Should().Be(latest, "the migrations leave the documents as the app writes them");
        (await ScalarAsync(Names)).Should().Be(
            "ck_subject_relations_updates,post_revisions.updated_fields,subject_relations.updates,subject_relations_updates_not_null");
        const string Records = "SELECT string_agg(target || ':' || path_count, ',' ORDER BY target) FROM (SELECT target," +
            "count(*) AS path_count FROM scfd.nested_name_rewrites GROUP BY target) AS counted";
        var records = await ScalarAsync(Records);
        records.Should().Contain("link_readings.fields:2").And.Contain("posts.base:2").And.Contain("processing_results.result:4")
            .And.Contain("subscription_event.payload:");
        const string CopiedPaths = "SELECT string_agg(array_to_string(path,'.'), ',' " +
            "ORDER BY array_to_string(path,'.') COLLATE \"C\") FROM scfd.copied_listing_rewrites";
        var copied = await ScalarAsync(CopiedPaths);
        copied.Should().Be("listing.evidence.0.path,listing.features.0.present,listing.offers.0.negotiable," +
            "listing.publisher.verified,listing.unknownValues.0.path");
        await ExecuteAsync(ReapplySql());
        (await DocumentsAsync()).Should().Be(latest, "a rerun changes nothing");
        (await ScalarAsync(Records)).Should().Be(records);
        (await ScalarAsync(CopiedPaths)).Should().Be(copied);

        // The post, its listing facts and its revisions.
        var read = (await posts.GetPostAsync(post.Id)).ValueOrThrow().Base;
        read.Language!.IsMixed.Should().BeTrue();
        read.Prices.Single().IsNegotiable.Should().BeTrue();
        read.Dates.Single().IsYearInferred.Should().BeTrue();
        var listing = ListingProjection.Read(read.Extras["listing"])!;
        listing.Offers.Single().IsNegotiable.Should().BeTrue();
        listing.Features.Single().IsPresent.Should().BeTrue();
        listing.Publisher!.IsVerified.Should().BeTrue();
        (await overview.ListPostRevisionsAsync(post.Id)).ValueOrThrow().Should().BeEquivalentTo(revisions);

        // The delivered event passes the stored extras.event through; the feed waits for older transactions to close.
        var delivered = (await delivery.PullAsync(subscription.Id)).ValueOrThrow().Data;
        for (var wait = 0; wait < 300 && delivered.Count == 0; wait++)
        {
            await Task.Delay(100);
            delivered = (await delivery.PullAsync(subscription.Id)).ValueOrThrow().Data;
        }

        delivered.Should().NotBeEmpty();
        delivered.Should().OnlyContain(item => item.Data!.Value.GetProperty("language").GetProperty("isMixed").GetBoolean()
            && item.Data!.Value.GetProperty("offers")[0].GetProperty("isNegotiable").GetBoolean());

        // Processor results, as served.
        var results = (await processing.ListAsync(post.Id)).ValueOrThrow();
        var rental = results.Single(item => item.Processor == "rental-terms@2").Output!.Value;
        rental.GetProperty("isFromCache").GetBoolean().Should().BeTrue();
        rental.GetProperty("isInputTruncated").GetBoolean().Should().BeTrue();
        rental.GetProperty("inferences").EnumerateArray().Select(item => item.GetProperty("isPriced").GetBoolean()).Should().Equal(true, false);
        results.Single(item => item.Processor == "other").Output!.Value.GetProperty("fromCache").GetBoolean().Should().BeTrue();
        var summary = results.Single(item => item.Processor == "saved-reading@1").Output!.Value.GetProperty("listing");
        var copy = ListingProjection.Read(summary)!;
        copy.Offers.Single().IsNegotiable.Should().BeTrue();
        copy.Features.Single().IsPresent.Should().BeTrue();
        copy.Publisher!.IsVerified.Should().BeTrue();
        summary.GetProperty("evidence")[0].GetProperty("path").GetString().Should().Be("/offers/0/isNegotiable");
        summary.GetProperty("unknownValues")[0].GetProperty("path").GetString().Should().Be("/publisher/isVerified");

        // Subjects: the bound posts and the change feed.
        (await subjects.ListPostsAsync(subjectId)).ValueOrThrow().Data.Single().Updates.Should()
            .Equal(SubjectPostUpdateType.Dates, SubjectPostUpdateType.Place);
        var feed = (await subjects.PullEventsAsync()).ValueOrThrow().Data;
        for (var wait = 0; wait < 300 && feed.All(item => item.Type != SubjectEventType.OccurrenceUpdated); wait++)
        {
            await Task.Delay(100);
            feed = (await subjects.PullEventsAsync()).ValueOrThrow().Data;
        }

        feed.Single(item => item.Type == SubjectEventType.OccurrenceUpdated).Updates.Should().Equal(SubjectEventUpdateType.Status);

        // Rows written since the migrations keep their new names through the rollback.
        var second = (await posts.SaveCaptureAsync(source.Id, null, Capture("second", "Design days"), NamedEnvelope("Design days")))
            .ValueOrThrow().Post;
        await SeedResultsAsync(second.Links[0].Id, run.Id);
        var added = Lines(await DocumentsAsync()).Except(Lines(latest)).ToList();
        added.Should().NotBeEmpty();

        (await runner.RollbackAsync(targetOrdinal: 69, CancellationToken.None)).ValueOrThrow().Should().Equal(reverted);
        var restored = await DocumentsAsync();
        Lines(restored).Should().BeEquivalentTo(Lines(old).Concat(added), "only the recorded names revert");

        // The claim reads the run's frozen settings and the work item's plan, and writes, so it follows the rollback.
        (await runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(applied);
        var claim = await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None);
        claim!.Frozen.Adapter.Steps[0].Requires.ShouldQueueAtHostPace.Should().BeTrue();
        claim.Plan.Requirements.ShouldQueueAtHostPace.Should().BeTrue();
    }

    [Fact]
    public async Task ApplyPending_ShouldRenameTheReaderKeys074Names_ForTheAppsReads_AndRollbackShouldRevertOnlyTheRecordedKeys()
    {
        string[] applied = ["074-reader-evidence-names", "075-opengraph-reader-keys", "076-publisher-description-required", "077-post-publisher-logo", "078-publisher-registration-flag", "079-source-asset-uuid-v7", "080-enum-member-names", "081-post-source-shape", "082-drop-source-check-policy", "083-wod-schema-ids", "084-run-change-notify", "085-post-publisher-logo-required", "086-content-source-categories", "087-content-source-category-member-identity", "088-entity-updates"];
        string[] reverted = ["088-entity-updates", "087-content-source-category-member-identity", "086-content-source-categories", "085-post-publisher-logo-required", "084-run-change-notify", "083-wod-schema-ids", "082-drop-source-check-policy", "081-post-source-shape", "080-enum-member-names", "079-source-asset-uuid-v7", "078-publisher-registration-flag", "077-post-publisher-logo", "076-publisher-description-required", "075-opengraph-reader-keys", "074-reader-evidence-names"];
        var provider = await StartAsync(collection => collection.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery().AddScfdPostSources());
        var runner = provider.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);
        using var scope = provider.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();

        var source = (await registry.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("mstar.uz", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("mstar.uz") },
        })).ValueOrThrow();
        var other = (await registry.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("other.uz", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("other.uz") },
        })).ValueOrThrow();
        var pipeline = (await registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = source.Id, Scope = new PipelineScope { Url = "https://mstar.uz/sitemap.xml" },
            Schedules = [new ScheduleDeclaration { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 4 } }],
        })).ValueOrThrow();
        var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" })).ValueOrThrow();
        var subscription = (await delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = tenant.Id, PipelineId = pipeline.Id, Schema = PostEnvelopeConstants.EventSchema, BackfillModeType = BackfillModeType.None,
        })).ValueOrThrow();
        var post = (await posts.SaveCaptureAsync(source.Id, null, Capture("show"), ReaderEnvelope("Fashion week"))).ValueOrThrow().Post;
        await posts.SaveCaptureAsync(source.Id, null, Capture("show", "Fashion week moved"), ReaderEnvelope("Fashion week moved"));
        // A post of another schema and the same keys elsewhere in its extras, which the migration leaves alone.
        var decoy = (await posts.SaveCaptureAsync(other.Id, null, Capture("decoy", "Design days"), ReaderEnvelope("Design days", isOther: true)))
            .ValueOrThrow().Post;
        var latest = await DocumentsAsync();

        // The rows keep their new keys through this rollback, which has recorded none; they take the old ones here.
        (await runner.RollbackAsync(targetOrdinal: 73, CancellationToken.None)).ValueOrThrow().Should().Equal(reverted);
        await ExecuteAsync($$$"""
            UPDATE scfd.posts SET base={{{OldReaderKeys("base")}}};
            UPDATE scfd.link_readings SET fields={{{OldReaderKeys("fields")}}};
            UPDATE scfd.subscription_event SET payload={{{OldReaderKeys("payload")}}};
            """);
        var old = await DocumentsAsync();
        old.Should().Contain("\"priceNegotiable\":").And.Contain("\"timeConflict\":").And.Contain("\"requiresReview\":")
            .And.NotContain("\"isPriceNegotiable\":").And.NotContain("\"hasTimeConflict\":").And.NotContain("\"isReviewRequired\":");

        (await runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(applied);
        Lines(await DocumentsAsync()).Should().Equal(Lines(latest), "the migration leaves the documents as the app writes them");
        const string Records = "SELECT string_agg(target || ':' || path_count, ',' ORDER BY target) FROM (SELECT target," +
            "count(*) AS path_count FROM scfd.reader_key_rewrites GROUP BY target) AS counted";
        var records = await ScalarAsync(Records);
        records.Should().Contain("link_readings.fields:5").And.Contain("posts.base:5").And.Contain("subscription_event.payload:");
        using var stream = typeof(ScfdModuleConstants).Assembly.GetManifestResourceStream("Migrations/074-reader-evidence-names/Apply.sql")!;
        using var text = new StreamReader(stream);
        await ExecuteAsync(await text.ReadToEndAsync());
        (await DocumentsAsync()).Should().Be(latest, "a rerun changes nothing");
        (await ScalarAsync(Records)).Should().Be(records);

        // The post as the app reads it, and the delivered event, which passes the stored extras.event through.
        var read = (await posts.GetPostAsync(post.Id)).ValueOrThrow().Base;
        read.Extras["source"].GetProperty("fields").GetProperty("isPriceNegotiable").GetBoolean().Should().BeTrue();
        (await posts.GetPostAsync(post.Id)).ValueOrThrow().Links[0].SourceFields!.Value.GetProperty("fields")
            .GetProperty("isPriceNegotiable").GetBoolean().Should().BeTrue();
        read.Extras["schemaOrg"].GetProperty("anons").GetProperty("hasTimeConflict").GetBoolean().Should().BeTrue();
        read.Extras["schemaOrg"].GetProperty("instagram").GetProperty("isReviewRequired").GetBoolean().Should().BeTrue();
        read.Extras["event"].GetProperty("schemaOrg").GetProperty("anons").GetProperty("hasTimeConflict").GetBoolean().Should().BeTrue();
        var kept = (await posts.GetPostAsync(decoy.Id)).ValueOrThrow().Base;
        kept.Extras["source"].GetProperty("fields").GetProperty("priceNegotiable").GetBoolean().Should().BeTrue();
        kept.Extras["other"].GetProperty("timeConflict").GetBoolean().Should().BeTrue();
        var delivered = (await delivery.PullAsync(subscription.Id)).ValueOrThrow().Data;
        for (var wait = 0; wait < 300 && delivered.Count == 0; wait++)
        {
            await Task.Delay(100);
            delivered = (await delivery.PullAsync(subscription.Id)).ValueOrThrow().Data;
        }

        delivered.Should().NotBeEmpty();
        delivered.Should().OnlyContain(item => item.Data!.Value.GetProperty("schemaOrg").GetProperty("anons").GetProperty("hasTimeConflict").GetBoolean());

        // A row written since the migration keeps its new keys through the rollback.
        await posts.SaveCaptureAsync(source.Id, null, Capture("second", "Design week"), ReaderEnvelope("Design week"));
        var added = Lines(await DocumentsAsync()).Except(Lines(latest)).ToList();
        added.Should().NotBeEmpty();

        (await runner.RollbackAsync(targetOrdinal: 73, CancellationToken.None)).ValueOrThrow().Should().Equal(reverted);
        Lines(await DocumentsAsync()).Should().BeEquivalentTo(Lines(old).Concat(added), "only the recorded keys revert");
    }

    [Fact]
    public async Task ApplyPending_ShouldRenameTheOpenGraphKeys075Names_ForTheAppsReads_AndRollbackShouldRevertOnlyTheRecordedKeys()
    {
        string[] applied = ["075-opengraph-reader-keys", "076-publisher-description-required", "077-post-publisher-logo", "078-publisher-registration-flag", "079-source-asset-uuid-v7", "080-enum-member-names", "081-post-source-shape", "082-drop-source-check-policy", "083-wod-schema-ids", "084-run-change-notify", "085-post-publisher-logo-required", "086-content-source-categories", "087-content-source-category-member-identity", "088-entity-updates"];
        string[] reverted = ["088-entity-updates", "087-content-source-category-member-identity", "086-content-source-categories", "085-post-publisher-logo-required", "084-run-change-notify", "083-wod-schema-ids", "082-drop-source-check-policy", "081-post-source-shape", "080-enum-member-names", "079-source-asset-uuid-v7", "078-publisher-registration-flag", "077-post-publisher-logo", "076-publisher-description-required", "075-opengraph-reader-keys"];
        string[] newKeys = ["isReviewRequired", "wasEdited"];
        string[] oldKeys = ["priceNegotiable", "timeConflict", "requiresReview", "edited"];
        var provider = await StartAsync(collection => collection.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery().AddScfdPostSources());
        var runner = provider.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);
        using var scope = provider.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        var extractor = scope.ServiceProvider.GetRequiredService<IPostExtractor>();

        var source = (await registry.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("mstar.uz", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("mstar.uz") },
        })).ValueOrThrow();
        var pipeline = (await registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = source.Id, Scope = new PipelineScope { Url = "https://mstar.uz/sitemap.xml" },
            Schedules = [new ScheduleDeclaration { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 4 } }],
        })).ValueOrThrow();
        var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" })).ValueOrThrow();
        var subscription = (await delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = tenant.Id, PipelineId = pipeline.Id, Schema = PostEnvelopeConstants.EventSchema, BackfillModeType = BackfillModeType.None,
        })).ValueOrThrow();

        async Task<Guid> SaveAsync(string key, string node)
        {
            var capture = ReaderCapture(key, node);
            var envelope = (await extractor.ExtractAsync(capture, new ExtractionRequest { DefaultType = PostType.Event })).ValueOrThrow();

            return (await posts.SaveCaptureAsync(source.Id, null, capture, envelope)).ValueOrThrow().Post.Id;
        }

        // The nodes the Telegram and Instagram readers return today; the decoy holds the old names elsewhere.
        var telegram = await SaveAsync("telegram", """
            {"reader":"page","title":"Fashion week","text":"Fashion week opens in Tashkent.","author":"@fashion",
            "telegram":{"recordKind":"post","channel":"fashion","messageId":7,"wasEdited":true,"eventDateStatus":"not-extracted-from-text","coverage":"bounded-recent-messages"}}
            """);
        var instagram = await SaveAsync("instagram", """
            {"reader":"page","title":"Design days","text":"Design days opens in Tashkent.","author":"@design",
            "instagram":{"recordKind":"post","username":"design","mediaId":"9","isReviewRequired":true,"eventDateStatus":"not-extracted-from-caption","coverage":"bounded-recent-media"}}
            """);
        var announcement = await SaveAsync("announcement", """
            {"@context":"https://schema.org","@type":"Event","name":"Design show","description":"Design show opens in Tashkent.","url":"https://mstar.uz/announcement",
            "organizer":{"name":"@design","url":"https://mstar.uz/design"},
            "instagram":{"recordKind":"announcement","username":"design","mediaId":"10","isReviewRequired":true}}
            """);
        var decoy = await SaveAsync("decoy", """
            {"reader":"page","title":"Art days","text":"Art days opens in Tashkent.","author":"@art","other":{"requiresReview":true,"edited":true}}
            """);
        var latest = await DocumentsAsync();

        // Where the writers put the renamed keys: the post envelope of each table, a delivered one under base.
        string[] paths = ["extras.event.schemaOrg.instagram.isReviewRequired", "extras.openGraph.instagram.isReviewRequired",
            "extras.openGraph.telegram.wasEdited", "extras.schemaOrg.instagram.isReviewRequired"];
        (await PathsAsync(newKeys)).Should().Equal(
            paths.Select(path => "link_readings.fields:" + path)
                .Concat(paths.Select(path => "posts.base:" + path))
                .Concat(paths.Select(path => "subscription_event.payload:base." + path)));

        // The rows keep their new keys through this rollback, which has recorded none; they take the old ones here.
        (await runner.RollbackAsync(targetOrdinal: 74, CancellationToken.None)).ValueOrThrow().Should().Equal(reverted);
        await ExecuteAsync($"""
            UPDATE scfd.posts SET base={OldOpenGraphKeys("base", "")};
            UPDATE scfd.link_readings SET fields={OldOpenGraphKeys("fields", "")};
            UPDATE scfd.subscription_event SET payload={OldOpenGraphKeys("payload", "base,")};
            """);
        var old = await DocumentsAsync();
        old.Should().NotBe(latest);
        string[] oldPaths = ["extras.openGraph.instagram.requiresReview", "extras.openGraph.other.edited", "extras.openGraph.other.requiresReview", "extras.openGraph.telegram.edited"];
        (await PathsAsync(oldKeys)).Should().Equal(
            oldPaths.Select(path => "link_readings.fields:" + path)
                .Concat(oldPaths.Select(path => "posts.base:" + path))
                .Concat(oldPaths.Select(path => "subscription_event.payload:base." + path)));

        (await runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(applied);
        Lines(await DocumentsAsync()).Should().Equal(Lines(latest), "the migration leaves the documents as the app writes them");
        const string Records = "SELECT string_agg(target || ':' || path_count, ',' ORDER BY target) FROM (SELECT target," +
            "count(*) AS path_count FROM scfd.opengraph_key_rewrites GROUP BY target) AS counted";
        var records = await ScalarAsync(Records);
        records.Should().Be("link_readings.fields:2,posts.base:2,subscription_event.payload:2");
        using var stream = typeof(ScfdModuleConstants).Assembly.GetManifestResourceStream("Migrations/075-opengraph-reader-keys/Apply.sql")!;
        using var text = new StreamReader(stream);
        await ExecuteAsync(await text.ReadToEndAsync());
        (await DocumentsAsync()).Should().Be(latest, "a rerun changes nothing");
        (await ScalarAsync(Records)).Should().Be(records);

        // The keys of other nodes stay where the migration looks for none, and the walk finds no other old name.
        string[] kept = ["extras.openGraph.other.edited", "extras.openGraph.other.requiresReview"];
        (await PathsAsync(oldKeys)).Should().Equal(
            kept.Select(path => "link_readings.fields:" + path)
                .Concat(kept.Select(path => "posts.base:" + path))
                .Concat(kept.Select(path => "subscription_event.payload:base." + path)));

        // The posts as the app reads them, and the delivered events, which pass the stored extras through.
        var telegramRead = (await posts.GetPostAsync(telegram)).ValueOrThrow().Base.Extras["openGraph"].GetProperty("telegram");
        telegramRead.GetProperty("wasEdited").GetBoolean().Should().BeTrue();
        telegramRead.TryGetProperty("edited", out _).Should().BeFalse();
        var instagramRead = (await posts.GetPostAsync(instagram)).ValueOrThrow().Base.Extras["openGraph"].GetProperty("instagram");
        instagramRead.GetProperty("isReviewRequired").GetBoolean().Should().BeTrue();
        instagramRead.TryGetProperty("requiresReview", out _).Should().BeFalse();
        (await posts.GetPostAsync(announcement)).ValueOrThrow().Base.Extras["schemaOrg"].GetProperty("instagram")
            .GetProperty("isReviewRequired").GetBoolean().Should().BeTrue();
        var other = (await posts.GetPostAsync(decoy)).ValueOrThrow().Base.Extras["openGraph"].GetProperty("other");
        other.GetProperty("edited").GetBoolean().Should().BeTrue();
        other.GetProperty("requiresReview").GetBoolean().Should().BeTrue();
        var delivered = (await delivery.PullAsync(subscription.Id)).ValueOrThrow().Data;
        for (var wait = 0; wait < 300 && delivered.Count == 0; wait++)
        {
            await Task.Delay(100);
            delivered = (await delivery.PullAsync(subscription.Id)).ValueOrThrow().Data;
        }

        // The delivered data is the stored extras.event: the schemaOrg copy has the 074 name, and no event an old one.
        var texts = delivered.Select(item => item.Data!.Value.GetRawText()).ToList();
        texts.Should().Contain(text => text.Contains("\"isReviewRequired\":true"));
        texts.Should().OnlyContain(text => !text.Contains("\"requiresReview\"") && !text.Contains("\"edited\"") && !text.Contains("\"openGraph\""));

        // A row written since the migration keeps its new keys through the rollback.
        await SaveAsync("second", """
            {"reader":"page","title":"Design week","text":"Design week opens in Tashkent.","author":"@fashion","telegram":{"recordKind":"post","channel":"fashion","messageId":8,"wasEdited":true}}
            """);
        var added = Lines(await DocumentsAsync()).Except(Lines(latest)).ToList();
        added.Should().NotBeEmpty();

        (await runner.RollbackAsync(targetOrdinal: 74, CancellationToken.None)).ValueOrThrow().Should().Equal(reverted);
        Lines(await DocumentsAsync()).Should().BeEquivalentTo(Lines(old).Concat(added), "only the recorded keys revert");
        (await ScalarAsync("SELECT (to_regclass('scfd.opengraph_key_rewrites') IS NULL)::text")).Should().Be("true");
    }

    /// <summary>Fills descriptions by legacy or registry key and reverts the recorded fills.</summary>
    [Fact]
    public async Task ApplyPending_ShouldFillTheDeclaredDescriptions076Names_ForTheAppsReads_AndRollbackShouldRevertOnlyTheRecordedPublishers()
    {
        string[] applied = ["076-publisher-description-required", "077-post-publisher-logo", "078-publisher-registration-flag", "079-source-asset-uuid-v7", "080-enum-member-names", "081-post-source-shape", "082-drop-source-check-policy", "083-wod-schema-ids", "084-run-change-notify", "085-post-publisher-logo-required", "086-content-source-categories", "087-content-source-category-member-identity", "088-entity-updates"];
        var provider = await StartAsync(collection => collection.AddScfdPostSources());
        var runner = provider.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);
        using var scope = provider.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();

        // 075 lets a publisher go without a description; two have none, and a third has one of its own.
        (await runner.RollbackAsync(targetOrdinal: 75, CancellationToken.None)).ValueOrThrow().Should().Equal(applied.Reverse());
        await ExecuteAsync("""
            INSERT INTO scfd.post_publishers (id, key, name, description, created_at, updated_at, is_declared) VALUES
                (gen_random_uuid(), 'teplo', 'Teplo Store', NULL, now(), now(), true),
                ('ab4865b4-04c1-4493-9751-cdc1b7d8b6c4', 'olx', 'OLX', NULL, now(), now(), true),
                (gen_random_uuid(), 'afisha', 'Afisha Uzbekistan', 'Kept by its row.', now(), now(), true)
            """);

        (await runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(applied);
        const string Records = "SELECT coalesce(string_agg(key || ':' || coalesce(old_value, 'null'), ',' ORDER BY key), '') FROM scfd.publisher_description_fills";
        (await ScalarAsync(Records)).Should().Be("olx:null,teplo:null");

        async Task<Dictionary<string, string>> DescriptionsAsync() =>
            (await registry.ListPostPublishersAsync()).ValueOrThrow().ToDictionary(publisher => publisher.Key, publisher => publisher.Description);

        var read = await DescriptionsAsync();
        read["teplo"].Should().StartWith("Teplo Store, ").And.Be(read["teplo"].Trim());
        read["olx"].Should().StartWith("OLX Uzbekistan, ");
        var declarations = scope.ServiceProvider.GetRequiredService<IPostPublisherDeclarations>();
        var legacy = (await declarations.DeclarePostPublisherAsync(new()
        {
            Logo = PostPublisherTestLogo.Svg,
            Key = new OrganizationKey("olx"), Name = "OLX", Description = read["olx"],
        })).ValueOrThrow();
        legacy.Id.Should().Be(Guid.Parse("ab4865b4-04c1-4493-9751-cdc1b7d8b6c4"));
        legacy.Key.Should().Be("olx");
        read["afisha"].Should().Be("Kept by its row.", "a publisher with a description is neither filled nor recorded");

        // The column takes no NULL and no blank value now, and the old check is replaced, not joined by a second one.
        var missing = await FluentActions.Awaiting(() => ExecuteAsync("""
            INSERT INTO scfd.content_publishers (id, key, name, description, created_at, updated_at, is_registered, logo_file_id)
            VALUES (gen_random_uuid(), 'no_description', 'No description', NULL, now(), now(), true, gen_random_uuid())
            """)).Should().ThrowAsync<PostgresException>();
        missing.Which.SqlState.Should().Be("23502");
        await FluentActions.Awaiting(() => ExecuteAsync("""
            INSERT INTO scfd.content_publishers (id, key, name, description, created_at, updated_at, is_registered, logo_file_id)
            VALUES (gen_random_uuid(), 'blank_description', 'Blank description', '  ', now(), now(), true, gen_random_uuid())
            """)).Should().ThrowAsync<PostgresException>().Where(failure => failure.ConstraintName == "ck_content_publishers_description");
        (await ScalarAsync("SELECT count(*)::text FROM pg_constraint WHERE conrelid = 'scfd.content_publishers'::regclass AND conname LIKE 'ck_content_publishers_description%'"))
            .Should().Be("1");

        using var stream = typeof(ScfdModuleConstants).Assembly.GetManifestResourceStream("Migrations/076-publisher-description-required/Apply.sql")!;
        using var text = new StreamReader(stream);
        // 076 names the publisher store as it stood, so its rerun waits for the schema 088 renames it in
        (await runner.RollbackAsync(targetOrdinal: 87, CancellationToken.None)).ValueOrThrow().Should().Equal("088-entity-updates");
        await ExecuteAsync(await text.ReadToEndAsync());
        (await runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal("088-entity-updates");
        (await DescriptionsAsync()).Should().BeEquivalentTo(read, "a rerun changes nothing");
        (await ScalarAsync(Records)).Should().Be("olx:null,teplo:null");

        // A publisher the app declares after the migration has its own description.
        var added = await registry.Declarer().PublisherIdAsync("added_since");
        added.Should().NotBeEmpty();
        var after = await DescriptionsAsync();

        (await runner.RollbackAsync(targetOrdinal: 75, CancellationToken.None)).ValueOrThrow().Should().Equal(applied.Reverse());
        (await ScalarAsync("SELECT string_agg(key || ':' || coalesce(description, 'null'), ',' ORDER BY key) FROM scfd.post_publishers"))
            .Should().Be($"added_since:{after["added_since"]},afisha:Kept by its row.,olx:null,teplo:null", "only the recorded publishers revert");
        (await ScalarAsync("SELECT (to_regclass('scfd.publisher_description_fills') IS NULL)::text")).Should().Be("true");
        await ExecuteAsync("""
            INSERT INTO scfd.post_publishers (id, key, name, description, created_at, updated_at, is_declared)
            VALUES (gen_random_uuid(), 'no_description', 'No description', NULL, now(), now(), true)
            """);
    }

    /// <summary>A publisher with no description and no declared key stops the migration, naming the key.</summary>
    [Fact]
    public async Task ApplyPending_ShouldStopNamingTheKey_WhenAPublisherWithoutADescriptionHasNoDeclaration()
    {
        var provider = await StartAsync(collection => collection.AddScfdPostSources());
        var runner = provider.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);

        (await runner.RollbackAsync(targetOrdinal: 75, CancellationToken.None)).ValueOrThrow().Should().Equal("088-entity-updates", "087-content-source-category-member-identity", "086-content-source-categories", "085-post-publisher-logo-required", "084-run-change-notify", "083-wod-schema-ids", "082-drop-source-check-policy", "081-post-source-shape", "080-enum-member-names", "079-source-asset-uuid-v7", "078-publisher-registration-flag", "077-post-publisher-logo", "076-publisher-description-required");
        await ExecuteAsync("""
            INSERT INTO scfd.post_publishers (id, key, name, description, created_at, updated_at, is_declared) VALUES
                (gen_random_uuid(), 'teplo', 'Teplo Store', NULL, now(), now(), true),
                (gen_random_uuid(), 'undeclared_publisher', 'Undeclared publisher', NULL, now(), now(), true)
            """);

        var failure = (await runner.ApplyPendingAsync("test", CancellationToken.None)).Should().BeOfType<Result<IReadOnlyList<string>>.Failure>().Subject;
        failure.Error.Message.Should().Contain("undeclared_publisher").And.NotContain("teplo");
        (await ScalarAsync("SELECT string_agg(key || ':' || coalesce(description, 'null'), ',' ORDER BY key) FROM scfd.post_publishers"))
            .Should().Be("teplo:null,undeclared_publisher:null", "the migration changes nothing when it stops");
        (await ScalarAsync("SELECT (to_regclass('scfd.publisher_description_fills') IS NULL)::text")).Should().Be("true");
    }

    /// <summary>A publisher with no logo stops 085, naming its key; once each has one the column is required.</summary>
    [Fact]
    public async Task ApplyPending_ShouldStopNamingThePublishersWithoutALogo_BeforeRequiringOne()
    {
        static string Nullable(string table) =>
            $"SELECT is_nullable FROM information_schema.columns WHERE table_schema = 'scfd' AND table_name = '{table}' AND column_name = 'logo_file_id'";
        // No logo-filling trigger here: it would give 'no_logo' a logo and the guard would have nothing to stop.
        var provider = await StartAsync(collection => collection.AddScfdPostSources(), fillLogos: false);
        var runner = provider.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);

        (await ScalarAsync("SELECT count(*)::text FROM pg_event_trigger")).Should().Be("0", "the guard test's database has no logo-filling trigger");
        (await ScalarAsync(Nullable("content_publishers"))).Should().Be("NO");
        (await runner.RollbackAsync(targetOrdinal: 84, CancellationToken.None)).ValueOrThrow().Should().Equal("088-entity-updates", "087-content-source-category-member-identity", "086-content-source-categories", "085-post-publisher-logo-required");
        (await ScalarAsync(Nullable("post_publishers"))).Should().Be("YES", "the rollback allows no logo again");
        await ExecuteAsync("""
            INSERT INTO scfd.post_publishers (id, key, name, description, logo_file_id, created_at, updated_at, is_registered) VALUES
                (gen_random_uuid(), 'with_logo', 'With logo', 'A publisher.', gen_random_uuid(), now(), now(), true),
                (gen_random_uuid(), 'no_logo', 'No logo', 'A publisher.', NULL, now(), now(), true)
            """);

        var failure = (await runner.ApplyPendingAsync("test", CancellationToken.None)).Should().BeOfType<Result<IReadOnlyList<string>>.Failure>().Subject;
        failure.Error.Message.Should().Contain("no_logo").And.NotContain("with_logo");
        (await ScalarAsync(Nullable("post_publishers"))).Should().Be("YES", "the migration changes nothing when it stops");

        await ExecuteAsync("UPDATE scfd.post_publishers SET logo_file_id = gen_random_uuid() WHERE logo_file_id IS NULL");
        (await runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal("085-post-publisher-logo-required", "086-content-source-categories", "087-content-source-category-member-identity", "088-entity-updates");
        (await ScalarAsync(Nullable("content_publishers"))).Should().Be("NO");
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
    private async Task<ServiceProvider> StartAsync(Action<IServiceCollection> compose, bool fillLogos = true)
    {
        var collection = new ServiceCollection().AddLogging();
        collection.AddScfd().Configure(options => options.ConnectionString = connectionString);
        collection.AddFakeFiles();
        collection.Configure<MigrationOptions>(ScfdModuleConstants.MigrationSetName, options => options.AllowRollback = true);
        compose(collection);
        services = collection.BuildServiceProvider();
        await services.MigrateScfdOnStartupAsync("test");
        // A forward run from an older shape reaches 085 with publishers that have no logo; give each one, as the app's declare does.
        if (fillLogos)
            await ExecuteAsync(MigrationTests.FillPublisherLogos);

        return services;
    }

    private async Task<Guid> SeedSubjectAsync(Guid postId)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        var seen = DateTimeOffset.UtcNow;
        var subject = new SubjectEntity
        {
            Id = Guid.CreateVersion7(), SubjectType = SubjectJson.Wire(SubjectType.Event), Name = "Tashkent Fashion Week",
            NameKey = SubjectNames.Key("Tashkent Fashion Week"), PrimaryDomain = "style-fashion", Status = SubjectStatus.Active,
            Cadence = SubjectJson.Wire(CadenceType.Unknown), CadenceConfidence = 0, FirstSeenAt = seen, LastSeenAt = seen,
        };
        OccurrenceEntity Occurrence(string label, DateOnly starts) => new()
        {
            Id = Guid.CreateVersion7(), SubjectId = subject.Id, Label = label, Starts = starts, Precision = "day", Certainty = "estimated",
            IsPredicted = true, Status = OccurrenceStatus.Scheduled,
        };
        List<OccurrenceEntity> rows = [Occurrence("first", new DateOnly(2026, 12, 12)), Occurrence("next", new DateOnly(2027, 12, 12))];
        var changes = new OccurrenceChanges();
        foreach (var row in rows)
            changes.Add(row);
        var events = SubjectEventLog.Diff(null, subject, rows, postId, seen);
        var predicted = SubjectEventLog.Take(subject, rows);
        rows[0].IsPredicted = false;
        rows[0].Certainty = "stated";
        events.AddRange(SubjectEventLog.Diff(predicted, subject, rows, postId, seen));
        await PostgresSubjectRepository.SaveSubjectAsync(connection, transaction, subject, seen, CancellationToken.None);
        await PostgresSubjectRepository.SaveOccurrencesAsync(connection, transaction, rows, changes, seen, CancellationToken.None);
        await using (var relation = new NpgsqlCommand("""
            INSERT INTO scfd.subject_relations(post_id,subject_id,content_hash,use_case,occurrence_id,role_type,updates,confidence,created_at,updated_at)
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

    /// <summary>Builds the SQL that gives a run's frozen settings the keys the code wrote before 069.</summary>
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

    private const string Names = """
        SELECT string_agg(name, ',' ORDER BY name COLLATE "C") FROM (
            SELECT table_name || '.' || column_name AS name FROM information_schema.columns
            WHERE table_schema='scfd' AND (table_name,column_name) IN (('post_revisions','changed'),('post_revisions','updated_fields'),
                ('subject_relations','changes'),('subject_relations','updates'))
            UNION ALL
            SELECT conname::text FROM pg_constraint
            WHERE conrelid='scfd.subject_relations'::regclass AND conname ~ '(changes|updates)') AS names
        """;

    /// <summary>Writes the stored documents 070 to 072 rewrite, one line a row.</summary>
    private Task<string> DocumentsAsync() => ScalarAsync("""
        SELECT string_agg(line, E'\n' ORDER BY line COLLATE "C") FROM (
            SELECT 'posts ' || id || ' ' || base::text AS line FROM scfd.posts
            UNION ALL SELECT 'readings ' || link_id || ' ' || fields::text FROM scfd.link_readings
            UNION ALL SELECT 'delivered ' || subscription_id || ' ' || event_id || ' ' || payload::text FROM scfd.subscription_event
            UNION ALL SELECT 'runs ' || id || ' ' || frozen::text FROM scfd.runs
            UNION ALL SELECT 'work ' || id || ' ' || plan_ref::text FROM scfd.work_item
            UNION ALL SELECT 'events ' || event_id || ' ' || type || ' ' || payload::text FROM scfd.subject_events
            UNION ALL SELECT 'results ' || capture_id || ' ' || processor || ' ' || result::text FROM scfd.processing_results) AS lines
        """);

    private static string[] Lines(string documents) => documents.Split('\n');

    private static string ReapplySql() => string.Join('\n', new[] { "071-post-update-and-result-names", "072-saved-reading-listing-names" }
        .Select(name =>
        {
            using var stream = typeof(ScfdModuleConstants).Assembly.GetManifestResourceStream($"Migrations/{name}/Apply.sql")!;
            using var reader = new StreamReader(stream);

            return reader.ReadToEnd();
        }));

    /// <summary>Builds the SQL that gives a stored document the keys and pointers written before 070 and 071.</summary>
    private static string OldNames(string column)
    {
        var sql = $"{column}::text";
        foreach (var (now, before) in new[]
                 {
                     ("\"isMixed\":", "\"mixed\":"), ("\"isNegotiable\":", "\"negotiable\":"), ("\"isYearInferred\":", "\"yearInferred\":"),
                     ("\"isPresent\":", "\"present\":"), ("\"isVerified\":", "\"verified\":"),
                     ("\"shouldQueueAtHostPace\":", "\"queueAtHostPace\":"), ("\"updates\":", "\"changes\":"),
                     ("\"isFromCache\":", "\"fromCache\":"), ("\"isInputTruncated\":", "\"inputTruncated\":"),
                     ("\"isPriced\":", "\"priced\":"), ("/offers/0/isNegotiable", "/offers/0/negotiable"),
                     ("/publisher/isVerified", "/publisher/verified"),
                 })
            sql = $"replace({sql},'{now}','{before}')";

        return $"({sql})::jsonb";
    }

    /// <summary>Builds the SQL that gives a stored document the reader keys the code wrote before 074.</summary>
    private static string OldReaderKeys(string column)
    {
        var sql = $"{column}::text";
        foreach (var (now, before) in new[] { ("isPriceNegotiable", "priceNegotiable"), ("hasTimeConflict", "timeConflict"), ("isReviewRequired", "requiresReview") })
            sql = $"replace({sql},'\"{now}\":','\"{before}\":')";

        return $"({sql})::jsonb";
    }

    /// <summary>An envelope with a true value under every key 074 renames, or with their old names elsewhere.</summary>
    private static PostEnvelope ReaderEnvelope(string title, bool isOther = false) => Envelope() with
    {
        Title = title,
        Text = title + " opens in Tashkent.",
        Extras = isOther
            ? new Dictionary<string, JsonElement>
            {
                ["source"] = Json("""{"schema":"other.ad.v1","fields":{"priceNegotiable":true}}"""),
                ["other"] = Json("""{"timeConflict":true,"requiresReview":true}"""),
            }
            : new Dictionary<string, JsonElement>
            {
                ["source"] = Json("""{"schema":"domtut.ad.v1","parserVersion":"1","fields":{"isPriceNegotiable":true,"currency":"UZS"}}"""),
                ["schemaOrg"] = Json("""{"@type":"Event","anons":{"hasTimeConflict":true},"instagram":{"isReviewRequired":true}}"""),
                ["event"] = Json("""{"schemaOrg":{"anons":{"hasTimeConflict":true},"instagram":{"isReviewRequired":true}}}"""),
            },
    };

    private static JsonElement Json(string text) => JsonSerializer.Deserialize<JsonElement>(text);

    /// <summary>Builds the SQL that gives <c>extras.openGraph</c> the evidence keys written before 075.</summary>
    /// <param name="column">The document column.</param>
    /// <param name="under">The path of the envelope inside the column, as a comma-ended list of keys.</param>
    private static string OldOpenGraphKeys(string column, string under)
    {
        var sql = column;
        foreach (var (node, now, before) in new[] { ("instagram", "isReviewRequired", "requiresReview"), ("telegram", "wasEdited", "edited") })
        {
            var at = $"{under}extras,openGraph,{node}";
            sql = $"COALESCE(jsonb_set(({sql}) #- '{{{at},{now}}}', '{{{at},{before}}}', ({sql}) #> '{{{at},{now}}}'), {sql})";
        }

        return sql;
    }

    /// <summary>Writes a capture of a reader's structured node, which the extractor wraps in the envelope.</summary>
    private static Capture ReaderCapture(string key, string node) => new()
    {
        ExternalKey = key, Url = $"https://mstar.uz/{key}", RequestUrl = $"https://mstar.uz/{key}", FinalUrl = $"https://mstar.uz/{key}",
        CapturedAtUtc = DateTimeOffset.UtcNow, Body = Encoding.UTF8.GetBytes(node), ContentProjection = node,
        HttpStatus = 200, ContentType = "text/html", Structured = [Json(node)],
    };

    /// <summary>Lists each json path ending in one of the keys, as <c>table.column:path</c>.</summary>
    private async Task<string[]> PathsAsync(params string[] keys)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var columns = new List<(string Table, string Column)>();
        await using (var command = new NpgsqlCommand("""
            SELECT c.table_name, c.column_name FROM information_schema.columns c
            JOIN pg_class k ON k.relname = c.table_name JOIN pg_namespace n ON n.oid = k.relnamespace AND n.nspname = c.table_schema
            WHERE c.table_schema = 'scfd' AND c.data_type IN ('json', 'jsonb') AND k.relkind IN ('r', 'p') AND NOT k.relispartition
            ORDER BY 1, 2
            """, connection))
        {
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                columns.Add((reader.GetString(0), reader.GetString(1)));
        }

        var found = new List<string>();
        foreach (var (table, column) in columns)
        {
            await using var walk = new NpgsqlCommand($$"""
                WITH RECURSIVE walk(p, v) AS (
                    SELECT ARRAY[]::text[], x.{{column}}::jsonb FROM scfd.{{table}} x
                    UNION ALL
                    SELECT p || e.k, e.val FROM walk, LATERAL (
                        SELECT key AS k, value AS val FROM jsonb_each(CASE WHEN jsonb_typeof(v) = 'object' THEN v END)
                        UNION ALL
                        SELECT (i - 1)::text, a FROM jsonb_array_elements(CASE WHEN jsonb_typeof(v) = 'array' THEN v END) WITH ORDINALITY AS t(a, i)) e)
                SELECT DISTINCT regexp_replace(array_to_string(p, '.'), '\.[0-9]+(\.|$)', '.N\1', 'g') FROM walk
                WHERE cardinality(p) > 0 AND p[cardinality(p)] = ANY (@keys) ORDER BY 1
                """, connection);
            walk.Parameters.AddWithValue("keys", keys);
            await using var reader = await walk.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                found.Add($"{table}.{column}:{reader.GetString(0)}");
        }

        return [.. found];
    }

    /// <summary>Saves a link's rental-terms result and another processor's result under the old key names.</summary>
    private Task SeedResultsAsync(Guid linkId, Guid runId) => ExecuteAsync($$$"""
        INSERT INTO scfd.processing_results(capture_id,processor,link_id,run_id,next_ready_at,processed_at,result)
        SELECT reading.capture_id,item.processor,reading.link_id,'{{{runId}}}',now(),now(),item.result::jsonb
        FROM scfd.link_readings reading CROSS JOIN LATERAL (VALUES
            ('rental-terms@2','{"schema":"rental-terms@2","isInputTruncated":true,"isFromCache":true,"inferences":[{"isPriced":true},{"isPriced":false}]}'),
            ('saved-reading@1',jsonb_build_object('schema','saved-reading@1','title',reading.title,
                'listing',reading.fields #> '{extras,listing}','hasDescription',true)::text),
            ('other','{"schema":"other","fromCache":true,"inferences":[{"priced":true}],"listing":{"offers":[{"negotiable":true}]}}')
        ) AS item(processor,result)
        WHERE reading.link_id='{{{linkId}}}'
        """);

    /// <summary>An envelope with a true value under every renamed key of the post envelope and its extras.</summary>
    private static PostEnvelope NamedEnvelope(string title) => Envelope() with
    {
        Title = title,
        Text = title + " opens in Tashkent.",
        Language = new PostLanguage { Code = "ru", IsMixed = true },
        Prices = [new PostPrice { Amount = 100, Currency = "USD", IsNegotiable = true }],
        Dates = [new PostDate { RoleType = DateRoleType.Start, Value = "2026-12-12", PrecisionLevel = DatePrecisionLevel.Day, IsYearInferred = true }],
        Extras = new Dictionary<string, JsonElement>
        {
            ["listing"] = JsonSerializer.Deserialize<JsonElement>("""
                {"schema":"{{schema}}","property":{},"unit":{},"offers":[{"isNegotiable":true}],
                "features":[{"code":"lift","scope":"building","isPresent":true}],"publisher":{"isVerified":true},
                "mapping":{"sourceSchema":"olx@1","version":"1"},
                "evidence":[{"path":"/offers/0/isNegotiable","sourcePath":"/negotiable","raw":"yes","method":"native"}],
                "unknownValues":[{"path":"/publisher/isVerified","sourcePath":"/verified","raw":"?","reason":"unknown"}]}
                """.Replace("{{schema}}", PostEnvelopeConstants.ListingSchema)),
            ["event"] = JsonSerializer.Deserialize<JsonElement>(
                """{"language":{"code":"ru","isMixed":true},"offers":[{"isNegotiable":true,"free":false}]}"""),
        },
    };

    private static Task<IReadOnlyList<SearchMatch>> KeywordSearchAsync(PostgresPostSearchRepository search) =>
        search.SearchKeywordsAsync(new PostSearchCriteria { SearchText = "fashion" }, false, true, null, CancellationToken.None);

    private static Capture Capture(string key, string body = "Fashion week") => new()
    {
        ExternalKey = key, Url = $"https://mstar.uz/{key}", RequestUrl = $"https://mstar.uz/{key}", FinalUrl = $"https://mstar.uz/{key}",
        CapturedAtUtc = DateTimeOffset.UtcNow, Body = Encoding.UTF8.GetBytes(body), ContentProjection = body,
        HttpStatus = 200, ContentType = "text/html",
    };

    private static PostEnvelope Envelope() => new()
    {
        Type = PostType.Event, Title = "Fashion week", Text = "Fashion week opens in Tashkent.", Language = new PostLanguage { Code = "en" },
        Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
    };

    private static void SameJson(string actual, string expected) =>
        JsonNode.DeepEquals(JsonNode.Parse(actual), JsonNode.Parse(expected)).Should().BeTrue($"{actual} should read as {expected}");

    /// <summary>Writes every row of a schema as JSON, column names included, but not the migrations' records.</summary>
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
