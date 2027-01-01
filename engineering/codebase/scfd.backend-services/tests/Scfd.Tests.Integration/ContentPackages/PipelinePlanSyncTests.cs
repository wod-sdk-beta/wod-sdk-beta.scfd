using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Scfd.Tests.Integration.Delivery;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace Scfd.Tests.Integration.ContentPackages;

/// <summary>The startup sync writes the declared pipeline plans and leaves every value and switch of an operator.</summary>
public sealed class PipelinePlanSyncTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 14, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Sync_ShouldInsertEachTargetWithItsSchedulesOff_WhenTheDatabaseIsFresh()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await StartAsync(connectionString, PlanSamples.Plan(PlanSamples.Stalls, PlanSamples.Fruit));

        var summary = await host.SyncedAsync();

        (summary.PipelineTargetsAdded, summary.PipelineTargetsUpdated).Should().Be((2, 0));
        var logged = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;
        (logged.Id, logged.Properties["PipelineTargetInsertedCount"], logged.Properties["PipelineTargetUpdatedCount"]).Should().Be((2102, 2, 0));
        var pipelines = await PipelinesAsync(host);
        pipelines.Select(row => row.TargetKey).Should().BeEquivalentTo("stalls", "fruit");
        var stalls = pipelines.Single(row => row.TargetKey == "stalls");
        stalls.Should().BeEquivalentTo(new
        {
            Name = "Market · stalls", Status = PipelineStatus.Active, IsPinned = false,
            Scope = new { Url = PlanSamples.Origin + "stalls", IsRestrictedToPath = false }, PlanSamples.Stalls.Limits,
        });
        stalls.Schedules.Select(row => (row.Type, row.ModeType, row.Every, row.Cron, row.TimeZone, row.IsEnabled)).Should().Equal(
            (WorkType.Capture, ScheduleModeType.Interval, TimeSpan.FromHours(2), null, PipelineConstants.DefaultTimeZone, false),
            (WorkType.Check, ScheduleModeType.Cron, null, "0 3 * * *", PipelineConstants.DefaultTimeZone, false));
    }

    [Fact]
    public async Task Sync_ShouldChangeNoRow_WhenItRunsTwice()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using (var first = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls, PlanSamples.Fruit)))
            await first.SyncedAsync();
        var rows = await PipelinePlanSnapshot.RowsAsync(connectionString);
        _clock.Advance(TimeSpan.FromHours(1));
        await using var second = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Fruit, PlanSamples.Stalls));

        var summary = await second.SyncedAsync();

        (summary.PipelineTargetsAdded, summary.PipelineTargetsUpdated).Should().Be((0, 0));
        (await PipelinePlanSnapshot.RowsAsync(connectionString)).Should().Be(rows).And.NotBeEmpty();
    }

    [Fact]
    public async Task Sync_ShouldGiveEqualPlans_WhenThePlansAreRegisteredInOppositeOrders()
    {
        var other = PackageSamples.Package([PackageSamples.Publisher("poster", "Poster")], [PackageSamples.Source("poster_site", "poster")]);
        var poster = new PipelinePlanDeclaration
        {
            ContentSourceKey = other.ContentSources[0].Key, Targets = [PlanSamples.Target("shows") with { Url = "https://poster_site.example/shows" }],
        };
        var reversed = PlanSamples.Plan([.. new[] { PlanSamples.Stalls, PlanSamples.Fruit }.Reverse()
            .Select(target => target with { Operations = [.. target.Operations.Reverse()] })]);
        await using TestDatabase forward = await SyncHost.CreateDatabaseAsync(), backward = await SyncHost.CreateDatabaseAsync();

        await using (var host = await StartAsync(forward, files: null, services =>
        {
            PlanSamples.Load(services, PlanSamples.Plan(PlanSamples.Stalls, PlanSamples.Fruit), poster);
            services.AddSingleton(other).UseReader(new PlanSamples.SiteAdapter(), "poster_site");
        }))
            await host.SyncedAsync();
        await using (var host = await StartAsync(backward, files: null, services =>
        {
            services.AddSingleton(other).UseReader(new PlanSamples.SiteAdapter(), "poster_site");
            PlanSamples.Load(services, poster, reversed, reversed);
        }))
            await host.SyncedAsync();

        var plans = await PipelinePlanSnapshot.PlansAsync(forward);
        plans.Split('\n').Should().HaveCount(3);
        (await PipelinePlanSnapshot.PlansAsync(backward)).Should().Be(plans);
    }

    [Fact]
    public async Task Sync_ShouldKeepTheOperatorsValue_WhenTheDeclarationChanges()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using (var first = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls)))
        {
            await first.SyncedAsync();
            var planned = (await PipelinesAsync(first)).Single();
            await UpdateAsync(first, planned, new PipelineUpdate
            {
                Name = "The operator's name", Scope = planned.Scope, Limits = new() { MaxItems = 200 },
                Schedules =
                [
                    new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6), IsEnabled = true },
                    new() { Type = WorkType.Check, ModeType = ScheduleModeType.Cron, Cron = "0 3 * * *", IsEnabled = false },
                ],
            });
            await ExecuteAsync(connectionString, "UPDATE scfd.pipelines SET status = 'paused', pause_reason_type = 'operator', auto_off_after = 3");
        }
        var stored = await ColumnsAsync(connectionString);

        await using var second = await StartAsync(connectionString, files, PlanSamples.Plan(Changed(PlanSamples.Stalls)));
        var summary = await second.SyncedAsync();

        (summary.PipelineTargetsAdded, summary.PipelineTargetsUpdated).Should().Be((0, 1));
        var pipeline = (await PipelinesAsync(second)).Single();
        pipeline.Name.Should().Be("The operator's name");
        pipeline.Limits.Should().Be(new PipelineLimits { MaxPages = 9, MaxItems = 200, MaxRequests = 90, MaxBytes = 5_000, MaxDuration = TimeSpan.FromMinutes(20) },
            "only the member the operator set stays; the others follow the declaration");
        pipeline.Status.Should().Be(PipelineStatus.Paused);
        pipeline.Schedules.Select(row => (row.Type, row.Every, row.Cron, row.IsEnabled)).Should().Equal(
            (WorkType.Capture, TimeSpan.FromHours(6), null, true),
            (WorkType.Check, null, "0 4 * * *", false));
        (await ColumnsAsync(connectionString)).Should().Be(stored, "ids, the switches, the threshold and the due times stay");

        _clock.Advance(TimeSpan.FromHours(1));
        var rows = await PipelinePlanSnapshot.RowsAsync(connectionString);
        await second.SyncedAsync();
        (await PipelinePlanSnapshot.RowsAsync(connectionString)).Should().Be(rows, "the changed declaration is applied once");
    }

    [Fact]
    public async Task Sync_ShouldFollowTheDeclaration_WhenTheRowStillHoldsTheOldValue()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using (var first = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls)))
            await first.SyncedAsync();
        await ExecuteAsync(connectionString, "UPDATE scfd.schedules SET is_enabled = true, next_due_at = '2026-12-15T00:00:00Z'");
        var id = await ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.pipelines");
        var declared = Changed(PlanSamples.Stalls) with
        {
            Url = PlanSamples.Origin + "stalls/all",
            Operations = [PlanSamples.Stalls.Operations[0], .. Changed(PlanSamples.Stalls).Operations.Skip(1), new()
            {
                Type = WorkType.Refresh, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromDays(7),
            }],
        };

        await using var second = await StartAsync(connectionString, files, services =>
        {
            PlanSamples.Load(services, PlanSamples.Plan(declared));
            services.UseReader(new PlanSamples.SiteAdapter { Types = [WorkType.Capture, WorkType.Check, WorkType.Refresh] }, PlanSamples.SourceKey);
        });
        await second.SyncedAsync();

        var pipeline = (await PipelinesAsync(second)).Single();
        (pipeline.Id, pipeline.Name, pipeline.Scope.Url).Should().Be((id, declared.Name, declared.Url));
        pipeline.ScopeKey.Should().Contain(Uri.EscapeDataString("/stalls/all"));
        pipeline.Limits.Should().Be(declared.Limits);
        pipeline.Schedules.Select(row => (row.Type, row.Every, row.Cron, row.IsEnabled, IsDueKnown: row.NextDueAtUtc is not null)).Should().Equal(
            (WorkType.Capture, TimeSpan.FromHours(2), null, true, true),
            (WorkType.Refresh, TimeSpan.FromDays(7), null, false, false),
            (WorkType.Check, null, "0 4 * * *", true, false));
    }

    [Fact]
    public async Task Sync_ShouldAdoptTheLegacyRow_AndKeepItsIdAndSwitch_WhenItHoldsTheRoute()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        Guid sourceId;
        PipelineModel legacy;
        await using (var before = await StartAsync(connectionString, files))
        {
            sourceId = (await before.SyncedAsync()).AcceptedContentSourceIds.Single();
            legacy = await ValueAsync(before, registry => registry.DeclarePipelineAsync(new()
            {
                ContentSourceId = sourceId, Name = "Stalls · Haven", Scope = new() { Url = PlanSamples.Origin + "stalls" }, IsPinned = true,
                Limits = new() { MaxPages = 50, MaxItems = 500, MaxRequests = 80, MaxProbes = 100 },
                Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(3), IsEnabled = true }],
            }));
            legacy.TargetKey.Should().BeNull();
        }
        await ExecuteAsync(connectionString, "UPDATE scfd.schedules SET last_queued_at = '2026-12-14T08:00:00Z', next_due_at = '2026-12-14T11:00:00Z'");
        var stored = await ColumnsAsync(connectionString);

        await using var host = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls, PlanSamples.Fruit));
        var summary = await host.SyncedAsync();

        (summary.PipelineTargetsAdded, summary.PipelineTargetsUpdated).Should().Be((1, 1));
        var adopted = (await PipelinesAsync(host)).Single(row => row.TargetKey == "stalls");
        (adopted.Id, adopted.Name, adopted.IsPinned, adopted.Limits).Should().Be((legacy.Id, "Market · stalls", true, PlanSamples.Stalls.Limits));
        adopted.Schedules.Select(row => (row.Type, row.Every, row.IsEnabled)).Should().Equal(
            (WorkType.Capture, TimeSpan.FromHours(3), true), (WorkType.Check, null, false));
        (await ColumnsAsync(connectionString, $"p.id = '{legacy.Id}' AND s.type = 'capture'")).Should().Be(stored);
    }

    [Fact]
    public async Task Sync_ShouldGiveANewTargetTheImportedPosts_AndLinkNothingTwice()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        Guid sourceId, imported;
        await using (var before = await StartAsync(connectionString, files, services => LoadWithPosts(services, PlanSamples.Stalls)))
        {
            sourceId = (await before.SyncedAsync()).AcceptedContentSourceIds.Single();
            imported = await SaveAsync(before, sourceId, "imported", runId: null);
            var stalls = (await PipelinesAsync(before)).Single();
            await SaveAsync(before, sourceId, "found", await ScalarAsync<Guid>(connectionString, $$"""
                INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status,frozen)
                VALUES(gen_random_uuid(),'{{stalls.Id}}','capture','manual',now(),now(),'completed','{}') RETURNING id
                """));
        }

        await using (var host = await StartAsync(connectionString, files, services => LoadWithPosts(services, PlanSamples.Stalls, PlanSamples.Fruit)))
        {
            (await host.SyncedAsync()).PipelineTargetsAdded.Should().Be(1);

            var fruit = (await PipelinesAsync(host)).Single(row => row.TargetKey == "fruit");
            (await BackfilledAsync(host, fruit.Id)).Should().Equal([imported], "a run of the stalls target found the other post");
        }
        const string owned = "SELECT string_agg(row_to_json(f)::text, E'\n' ORDER BY f.link_id, f.pipeline_id) FROM scfd.post_link_pipelines f";
        var rows = await ScalarAsync<string>(connectionString, owned);
        _clock.Advance(TimeSpan.FromHours(1));
        await using var again = await StartAsync(connectionString, files, services => LoadWithPosts(services, PlanSamples.Stalls, PlanSamples.Fruit));

        await again.SyncedAsync();

        (await ScalarAsync<string>(connectionString, owned)).Should().Be(rows);
    }

    [Fact]
    public async Task Sync_ShouldWaitForAPostWrite_SoNoImportIsMissed_WhenThePlanHasNoCheck()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await StartAsync(connectionString, PlanSamples.Plan(PlanSamples.Stalls with { Operations = [PlanSamples.Stalls.Operations[0]] }));
        await using var writer = new NpgsqlConnection(connectionString);
        await writer.OpenAsync();
        await using var held = await writer.BeginTransactionAsync();
        await writer.LockPostsAsync(held, CancellationToken.None);

        var syncing = host.SyncedAsync();
        await PostsLock.WaitForWaitersAsync(connectionString, 1);
        await held.CommitAsync();

        (await syncing).PipelineTargetsAdded.Should().Be(1);
    }

    /// <summary>Interleaves the two by a rival that holds the row the first of them needs last.</summary>
    /// <param name="isImportFirst">Whether the import, not the sync, is the one that waits for the rival.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SyncAndImport_ShouldBothFinish_WhenTheyLockTheSamePipelinesAtOnce(bool isImportFirst)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        PipelineTargetSpec[] targets = [.. new[] { PlanSamples.Stalls, PlanSamples.Fruit, PlanSamples.Target("tools") }
            .Select(target => target with { Operations = [target.Operations[0]] })];
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        Guid sourceId;
        await using (var before = await StartAsync(connectionString, files, services => LoadWithPosts(services, targets)))
            sourceId = (await before.SyncedAsync()).AcceptedContentSourceIds.Single();
        var ids = await ScalarAsync<Guid[]>(connectionString, "SELECT array_agg(id ORDER BY id) FROM scfd.pipelines");
        // The rows lie in the table in the order that a statement without an order of its own would deadlock in.
        var (stored, held) = isImportFirst ? (new[] { ids[1], ids[2], ids[0] }, ids[2]) : (new[] { ids[2], ids[0], ids[1] }, ids[1]);
        foreach (string scan in new[] { "indexscan", "indexonlyscan", "bitmapscan" })
            await ExecuteAsync(connectionString, $"DO $$ BEGIN EXECUTE format('ALTER DATABASE %I SET enable_{scan} = off', current_database()); END $$");
        foreach (var id in stored)
            await ExecuteAsync(connectionString, $"UPDATE scfd.pipelines SET created_at = created_at WHERE id = '{id}'");
        await using var host = await StartAsync(connectionString, files, services => LoadWithPosts(services, targets));
        await using var rival = new NpgsqlConnection(connectionString);
        await rival.OpenAsync();
        await using var holding = await rival.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand($"SELECT 1 FROM scfd.pipelines WHERE id = '{held}' FOR UPDATE", rival, holding))
            await hold.ExecuteNonQueryAsync();

        Task Import()
        {
            return SaveAsync(host, sourceId, "imported", runId: null);
        }

        var first = isImportFirst ? Import() : host.SyncedAsync();
        await PostsLock.WaitForWaitersAsync(connectionString, 1);
        var second = isImportFirst ? host.SyncedAsync() : Import();
        await PostsLock.WaitForWaitersAsync(connectionString, 2);
        await holding.CommitAsync();

        await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(30));
        (await ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.post_link_pipelines")).Should().Be(3);
    }

    [Fact]
    public async Task Sync_ShouldNotWaitForACompletingItem_ThatHoldsItsPipelinesKey()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using (var before = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls)))
            await before.SyncedAsync();
        await using var host = await StartAsync(connectionString, files, PlanSamples.Plan(Changed(PlanSamples.Stalls)));
        await using var completion = new NpgsqlConnection(connectionString);
        await completion.OpenAsync();
        await using var held = await completion.BeginTransactionAsync();
        // As a completing item: the rows it writes hold their pipeline's key until its commit.
        await using (var insert = new NpgsqlCommand("SELECT 1 FROM scfd.pipelines FOR KEY SHARE", completion, held))
            await insert.ExecuteNonQueryAsync();

        (await host.SyncedAsync().WaitAsync(TimeSpan.FromSeconds(20))).PipelineTargetsUpdated.Should().Be(1);

        await completion.LockPostsAsync(held, CancellationToken.None);
    }

    [Theory]
    [InlineData("stalls")]
    [InlineData("legacy")]
    public async Task Sync_ShouldMakeStoredLinksCheckable_WhenThePlanAddsACheckSchedule(string path)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        // The target adopts the row at its own URL; beside another URL it is a new row of the same source.
        await using (var before = await StartAsync(connectionString, files, services => LoadWithPosts(services)))
        {
            var sourceId = (await before.SyncedAsync()).AcceptedContentSourceIds.Single();
            await ValueAsync(before, registry => registry.DeclarePipelineAsync(new() { ContentSourceId = sourceId, Scope = new() { Url = PlanSamples.Origin + path } }));
            await SaveAsync(before, sourceId, path + "/1", runId: null);
        }
        (await ScalarAsync<string>(connectionString, "SELECT check_capability FROM scfd.post_links")).Should().Be("none");

        await using var host = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls));
        await host.SyncedAsync();

        (await ScalarAsync<string>(connectionString, "SELECT check_capability FROM scfd.post_links")).Should().Be("full");
    }

    [Fact]
    public async Task Sync_ShouldWriteNothingAndWarnOnce_WhenAStoredTargetIsNoLongerDeclared()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using (var first = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls, PlanSamples.Fruit)))
        {
            await first.SyncedAsync();
            first.Parts.Events.SyncEvents.Should().NotContain(item => item.Id == 2106);
        }
        await ExecuteAsync(connectionString, "UPDATE scfd.schedules SET is_enabled = true");
        var rows = await PipelinePlanSnapshot.RowsAsync(connectionString);

        foreach (var (plans, undeclared) in new (PipelinePlanDeclaration[], string)[]
        {
            ([PlanSamples.Plan(PlanSamples.Stalls)], "market_site/fruit"),
            ([], "market_site/fruit, market_site/stalls"),
        })
        {
            await using var host = await StartAsync(connectionString, files, plans);
            var summary = await host.SyncedAsync();

            (summary.PipelineTargetsAdded, summary.PipelineTargetsUpdated).Should().Be((0, 0));
            var warning = host.Parts.Events.SyncEvents.Should().ContainSingle(item => item.Level == LogLevel.Warning).Subject;
            (warning.Id, warning.Properties["Targets"]).Should().Be((2106, undeclared));
        }

        // A host that loads the package without its adapter runs nothing of the source, so it has nothing to warn about.
        await using var passive = await StartAsync(connectionString, files, services => services.AddSingleton(PlanSamples.Package));
        await passive.SyncedAsync();
        passive.Parts.Events.SyncEvents.Should().ContainSingle().Which.Id.Should().Be(2102);
        (await PipelinePlanSnapshot.RowsAsync(connectionString)).Should().Be(rows);
    }

    [Fact]
    public async Task Sync_ShouldCountEveryUndeclaredTargetAndNameTheFirstTen_WhenMoreAreStored()
    {
        var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        string[] keys = [.. Enumerable.Range(1, 12).Select(number => $"section_{number:00}")];
        await using (var first = await StartAsync(connectionString, files, PlanSamples.Plan([.. keys.Select(PlanSamples.Target)])))
            await first.SyncedAsync();

        await using var host = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls));
        var summary = await host.SyncedAsync();

        summary.UndeclaredPipelineTargets.Should().HaveCount(12, "the summary keeps every target");
        var warning = host.Parts.Events.SyncEvents.Should().ContainSingle(item => item.Id == 2106).Subject;
        warning.Properties["TargetCount"].Should().Be(12);
        warning.Properties["Targets"].Should().Be(string.Join(", ", keys.Take(10).Select(key => "market_site/" + key)));
    }

    [Theory]
    [InlineData("route of another target", "RouteTaken")]
    [InlineData("route of a legacy row", "RouteTaken")]
    [InlineData("selection", "SelectionChanged")]
    [InlineData("operation", "UnsupportedOperation")]
    [InlineData("step", "MissingStep")]
    [InlineData("limits", "RefusedByAdapter")]
    [InlineData("adapter", "NoAdapter")]
    public async Task Sync_ShouldFailAndRollBack_WhenATargetCannotBeApplied(string broken, string code)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using (var first = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls, PlanSamples.Fruit)))
        {
            var sourceId = (await first.SyncedAsync()).AcceptedContentSourceIds.Single();
            await ValueAsync(first, registry => registry.DeclarePipelineAsync(new() { ContentSourceId = sourceId, Scope = new() { Url = PlanSamples.Origin + "legacy" } }));
        }
        // A new target and a stale publisher name show that a failure takes every earlier write back.
        await ExecuteAsync(connectionString, "UPDATE scfd.content_publishers SET name = 'Old name'");
        var rows = await PipelinePlanSnapshot.RowsAsync(connectionString);
        var stalls = broken switch
        {
            "route of another target" => PlanSamples.Stalls with { Url = PlanSamples.Fruit.Url },
            "route of a legacy row" => PlanSamples.Stalls with { Url = PlanSamples.Origin + "legacy" },
            "selection" => PlanSamples.Stalls with { Selection = new() { Section = "stands" } },
            "operation" => PlanSamples.Stalls with { Operations = [new() { Type = WorkType.Refresh, ModeType = ScheduleModeType.Manual }] },
            "limits" => PlanSamples.Stalls with { Limits = new() { MaxPages = 51 } },
            _ => PlanSamples.Stalls,
        };
        var targets = broken == "route of another target" ? [stalls] : new[] { stalls, PlanSamples.Target("bread") };

        await using var host = await StartAsync(connectionString, files, services =>
        {
            if (broken == "adapter")
                services.AddSingleton(PlanSamples.Package).AddSingleton(PlanSamples.Plan(targets));
            else
                PlanSamples.Load(services, PlanSamples.Plan(targets));
            if (broken == "step")
                services.RemoveAll<IStepBroker>();
        });
        var error = (await host.SyncAsync()).ShouldFail();

        (error.StageType, error.Type, error.ContentSourceKey?.Value).Should()
            .Be((ContentPackageSyncStageType.PipelinePlans, AppErrorType.Validation, PlanSamples.SourceKey));
        var logged = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;
        (logged.Id, logged.Properties["Failures"]).Should().Be((2103, $"-:Cause:Validation:{code}"));
        if (code is "NoAdapter" or "UnsupportedOperation" or "MissingStep")
            ((ValidationError)error.Cause!).Failures.Single().Message.Should().StartWith($"Content source {PlanSamples.SourceKey}: ");
        (await PipelinePlanSnapshot.RowsAsync(connectionString)).Should().Be(rows);
        (await ScalarAsync<string>(connectionString, "SELECT name FROM scfd.content_publishers")).Should().Be("Old name");
        host.Eligible.Ids.Should().BeEmpty();
    }

    [Fact]
    public async Task Sync_ShouldNameTheSourceAndWriteNothing_WhenTwoReadersAreBoundToIt()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using var host = await StartAsync(connectionString, files, services =>
        {
            PlanSamples.Load(services, PlanSamples.Plan(PlanSamples.Stalls));
            services.AddSingleton(new SourceReaderBinding(new GenericSourceAdapter(ContentSourceReadMethod.Page), new ContentSourceKey(PlanSamples.SourceKey)));
        });

        (await host.SyncAsync()).ShouldFail().StageType.Should().Be(ContentPackageSyncStageType.Composition);

        var logged = host.Parts.Events.SyncEvents.Should().ContainSingle().Subject;
        (logged.Id, logged.Properties["ContentSourceKey"], logged.Properties["Failures"]).Should().Be((2103, PlanSamples.SourceKey, "-:Cause:Validation:DuplicateReader"));
        (await ScalarAsync<long>(connectionString, "SELECT count(*) FROM scfd.content_publishers")).Should().Be(0);
        host.Parts.FileUploads.Uploads.Should().Be(0);
    }

    [Theory]
    [InlineData("stalls", "nuts", null)]
    [InlineData("nuts", "fruit", null)]
    [InlineData("stalls", "fruit", null)]
    [InlineData("nuts", "stalls", "bread")]
    [InlineData("nuts", "stalls", "zoo")]
    public async Task Sync_ShouldMoveAUrlBetweenTargets_WhateverTheirKeyOrder(
        string fruitUrl,
        string stallsUrl,
        string? taker)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        IReadOnlyList<PipelineModel> stored;
        await using (var first = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls, PlanSamples.Fruit)))
        {
            await first.SyncedAsync();
            stored = await PipelinesAsync(first);
        }
        List<PipelineTargetSpec> targets =
        [
            PlanSamples.Fruit with { Url = PlanSamples.Origin + fruitUrl }, PlanSamples.Stalls with { Url = PlanSamples.Origin + stallsUrl },
        ];
        // A new target may take the URL that the fruit target gives up, its key before or after the fruit's.
        if (taker is not null)
            targets.Add(PlanSamples.Target(taker) with { Url = PlanSamples.Fruit.Url });

        await using var host = await StartAsync(connectionString, files, PlanSamples.Plan([.. targets]));
        await host.SyncedAsync();

        var moved = await PipelinesAsync(host);
        moved.Select(row => (row.TargetKey, row.Scope.Url)).Should().BeEquivalentTo(targets.Select(target => ((string?)target.Key, (string?)target.Url)));
        moved.Select(row => row.ScopeKey).Should().BeEquivalentTo(targets.Select(target => PipelineScopes.KeyOf(new() { Url = target.Url })));
        foreach (var row in stored)
            moved.Single(item => item.TargetKey == row.TargetKey).Id.Should().Be(row.Id, "a target keeps its pipeline when its URL moves");
    }

    [Fact]
    public async Task Sync_ShouldLeaveAFreshDatabaseAsItWas_WhenTheSecondTargetFailsAfterEveryEarlierWrite()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        // Targets apply in key order, so the valid "bread" pipeline is written before "stalls" is refused.
        var refused = PlanSamples.Stalls with { Limits = new() { MaxPages = 51 } };
        await using var host = await StartAsync(connectionString, PlanSamples.Plan(PlanSamples.Target("bread"), refused));
        var content = await ContentStoreProbe.AllRowsAsync(connectionString);

        var error = (await host.SyncAsync()).ShouldFail();

        error.StageType.Should().Be(ContentPackageSyncStageType.PipelinePlans);
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(content, "publishers, sources, categories and settings roll back");
        (await PipelinePlanSnapshot.RowsAsync(connectionString)).Should().BeEmpty();
        host.Eligible.Ids.Should().BeEmpty();
    }

    [Theory]
    [InlineData("two plans for one source", false)]
    [InlineData("two plans for one source", true)]
    [InlineData("two packages declaring one source", false)]
    [InlineData("two packages declaring one source", true)]
    [InlineData("two packages declaring one publisher", false)]
    [InlineData("two packages declaring one publisher", true)]
    public async Task Sync_ShouldPublishNoPlanAndNoRow_WhenTwoDeclarationsConflictInEitherOrder(string conflict, bool isReversed)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var plan = PlanSamples.Plan(PlanSamples.Stalls);
        Action<IServiceCollection> rival = conflict switch
        {
            "two plans for one source" => services => services.AddSingleton(PlanSamples.Plan(PlanSamples.Fruit)),
            "two packages declaring one source" => services => services.AddSingleton(PackageSamples.Package(
                [PackageSamples.Publisher("rival", "Rival")], [PackageSamples.Source(PlanSamples.SourceKey, "rival")])),
            _ => services => services.AddSingleton(PackageSamples.Package(
                [PackageSamples.Publisher("market", "Rival market")], [PackageSamples.Source("rival_site", "market")])),
        };
        await using var host = await StartAsync(connectionString, files: null, services =>
        {
            if (isReversed)
                rival(services);
            PlanSamples.Load(services, plan);
            if (!isReversed)
                rival(services);
        });
        var content = await ContentStoreProbe.AllRowsAsync(connectionString);

        var error = (await host.SyncAsync()).ShouldFail();

        (error.StageType, error.Type).Should().Be((ContentPackageSyncStageType.Composition, AppErrorType.Validation));
        (await ContentStoreProbe.AllRowsAsync(connectionString)).Should().Equal(content);
        (await PipelinePlanSnapshot.RowsAsync(connectionString)).Should().BeEmpty();
        host.Parts.FileUploads.Uploads.Should().Be(0);
        host.Eligible.Ids.Should().BeEmpty();
    }

    [Fact]
    public async Task Sync_ShouldFailAtTheCompositionStage_WhenAPlanNamesASourceNoLoadedPackageDeclares()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        // No package at all: the check comes before the empty set returns early.
        await using var host = await StartAsync(connectionString, files: null, services => services.AddSingleton(PlanSamples.Plan(PlanSamples.Stalls)));

        var error = (await host.SyncAsync()).ShouldFail();

        (error.StageType, error.Type).Should().Be((ContentPackageSyncStageType.Composition, AppErrorType.Validation));
        host.Parts.Events.SyncEvents.Single().Properties["Failures"].Should().Be("-:Cause:Validation:ForeignSource");
    }

    [Fact]
    public async Task UpdatePipeline_ShouldAnswerConflict_WhenItMovesAPlannedPipelineToAnotherScope()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await StartAsync(connectionString, PlanSamples.Plan(PlanSamples.Stalls));
        await host.SyncedAsync();
        var planned = (await PipelinesAsync(host)).Single();
        var rows = await PipelinePlanSnapshot.RowsAsync(connectionString);

        foreach (var scope in new PipelineScope[] { new() { Url = PlanSamples.Origin + "elsewhere" }, planned.Scope with { IsRestrictedToPath = true } })
        {
            var moved = await host.RunAsync<IRegistrationBroker, Result<PipelineModel>>(registry =>
                registry.UpdatePipelineAsync(planned.Id, new() { Name = planned.Name, Scope = scope, Schedules = [] }));

            moved.Should().BeOfType<Result<PipelineModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Conflict);
        }

        (await PipelinePlanSnapshot.RowsAsync(connectionString)).Should().Be(rows);
        await UpdateAsync(host, planned, new() { Name = "Stalls", Scope = planned.Scope, Schedules = [] });
        (await PipelinesAsync(host)).Single().Name.Should().Be("Stalls");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sync_ShouldMakeStoredLinksCheckable_WhenAStandingCheckScheduleLeftThemUnchecked(bool isPlanned)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        if (isPlanned)
        {
            await using var first = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls));
            await first.SyncedAsync();
        }
        // A host whose adapter for the source plans no check saves the link and leaves it unchecked.
        await using (var blind = await StartAsync(connectionString, files, services =>
        {
            LoadWithPosts(services);
            services.UseReader(new PlanSamples.SiteAdapter { Types = [WorkType.Capture] }, PlanSamples.SourceKey);
        }))
        {
            var sourceId = (await blind.SyncedAsync()).AcceptedContentSourceIds.Single();
            if (!isPlanned)
                await ValueAsync(blind, registry => registry.DeclarePipelineAsync(new()
                {
                    ContentSourceId = sourceId, Scope = new() { Url = PlanSamples.Stalls.Url },
                    Schedules = [new() { Type = WorkType.Check, ModeType = ScheduleModeType.Cron, Cron = "0 3 * * *" }],
                }));
            await SaveAsync(blind, sourceId, "stalls/1", runId: null);
        }
        (await ScalarAsync<string>(connectionString, "SELECT check_capability FROM scfd.post_links")).Should().Be("none");

        await using var host = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls));
        await host.SyncedAsync();

        (await ScalarAsync<string>(connectionString, "SELECT check_capability FROM scfd.post_links")).Should().Be("full");
    }

    [Theory]
    [InlineData("0 3 * * *", ScheduleModeType.Manual, "capture")]
    [InlineData("0 5 * * *", ScheduleModeType.Cron, "capture check")]
    public async Task Sync_ShouldStopSchedulingADroppedOperation_UnlessItsRowHasAnOperatorsCadence(
        string storedCron,
        ScheduleModeType expected,
        string queued)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using (var first = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls)))
            await first.SyncedAsync();
        await ExecuteAsync(connectionString, "UPDATE scfd.schedules SET is_enabled = true, next_due_at = '2026-12-14T03:00:00Z'");
        await ExecuteAsync(connectionString, $"UPDATE scfd.schedules SET cron = '{storedCron}' WHERE type = 'check'");
        await using var second = await StartAsync(connectionString, files, LoadWithoutCheck);

        (await second.SyncedAsync()).PipelineTargetsUpdated.Should().Be(1);

        (await PipelinesAsync(second)).Single().Schedules
            .Select(row => (row.Type, row.ModeType, row.IsEnabled, row.TurnedOffAtUtc, IsDueKnown: row.NextDueAtUtc is not null)).Should().Equal(
                (WorkType.Capture, ScheduleModeType.Interval, true, (DateTimeOffset?)null, true),
                (WorkType.Check, expected, true, (DateTimeOffset?)null, expected != ScheduleModeType.Manual));
        await second.RunAsync<RunScheduler, int>(scheduler => scheduler.QueueDueAsync());
        (await ScalarAsync<string>(connectionString, "SELECT string_agg(type, ' ' ORDER BY type) FROM scfd.runs")).Should().Be(queued);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sync_ShouldGiveARestoredOperationTheDeclaredCadence_AndKeepItsSwitch(bool isTurnedOff)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using (var first = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls)))
            await first.SyncedAsync();
        await ExecuteAsync(connectionString, "UPDATE scfd.schedules SET is_enabled = true");
        if (isTurnedOff)
            await ExecuteAsync(connectionString,
                "UPDATE scfd.schedules SET is_enabled = false, turned_off_at = '2026-12-14T08:00:00Z' WHERE type = 'check'");
        await using (var second = await StartAsync(connectionString, files, LoadWithoutCheck))
            await second.SyncedAsync();
        var id = await ScalarAsync<Guid>(connectionString, "SELECT id FROM scfd.schedules WHERE type = 'check'");
        var restored = PlanSamples.Stalls with { Operations = [PlanSamples.Stalls.Operations[0], Changed(PlanSamples.Stalls).Operations[1]] };

        await using var third = await StartAsync(connectionString, files, PlanSamples.Plan(restored));
        await third.SyncedAsync();

        var check = (await PipelinesAsync(third)).Single().Schedules.Single(row => row.Type == WorkType.Check);
        (check.Id, check.ModeType, check.Cron, check.IsEnabled, check.TurnedOffAtUtc).Should().Be(
            (id, ScheduleModeType.Cron, "0 4 * * *", !isTurnedOff, isTurnedOff ? new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero) : null));
    }

    [Fact]
    public async Task Sync_ShouldKeepAnOperatorsCadence_WhenThePlanDropsAnOperationAndDeclaresItAgain()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using (var first = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls)))
            await first.SyncedAsync();
        await ExecuteAsync(connectionString, "UPDATE scfd.schedules SET cron = '0 5 * * *' WHERE type = 'check'");
        await using (var second = await StartAsync(connectionString, files, LoadWithoutCheck))
            await second.SyncedAsync();

        await using var third = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls));
        await third.SyncedAsync();

        (await PipelinesAsync(third)).Single().Schedules.Single(row => row.Type == WorkType.Check).Cron.Should().Be("0 5 * * *");
    }

    [Fact]
    public async Task TurnOn_ShouldLeaveADroppedOperationOff_WhenNobodyTurnedItOffBefore()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using (var first = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls)))
            await first.SyncedAsync();
        await using var second = await StartAsync(connectionString, files, LoadWithoutCheck);
        await second.SyncedAsync();
        var pipeline = (await PipelinesAsync(second)).Single();

        // As a setup's --schedules asks: each operation the pipeline was planned with, on.
        var turnedOn = await second.RunAsync<IPipelineScheduleService, Result>(schedules => schedules.TurnOnAsync(pipeline.Id,
        [
            .. PlanSamples.Stalls.Operations.Select(operation => new ScheduleDeclaration
            {
                Type = operation.Type, ModeType = operation.ModeType, Every = operation.Every, Cron = operation.Cron, IsEnabled = true,
            }),
        ]));

        turnedOn.Should().BeOfType<Result.Success>();
        (await PipelinesAsync(second)).Single().Schedules.Select(row => (row.Type, row.IsEnabled)).Should().Equal(
            (WorkType.Capture, true), (WorkType.Check, false));
    }

    [Theory]
    [InlineData("stands")]
    [InlineData("stalls")]
    public async Task Sync_ShouldRefuseANewKey_WhenADroppedTargetHasItsSelection(string path)
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using (var first = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls)))
            await first.SyncedAsync();
        await ExecuteAsync(connectionString, "UPDATE scfd.schedules SET is_enabled = true");
        var rows = await PipelinePlanSnapshot.RowsAsync(connectionString);
        var renamed = PlanSamples.Stalls with { Key = "stands", Url = PlanSamples.Origin + path };

        await using var second = await StartAsync(connectionString, files, PlanSamples.Plan(renamed));
        var error = (await second.SyncAsync()).ShouldFail();

        var failure = error.Cause.Should().BeOfType<ValidationError>().Which.Failures.Should().ContainSingle().Subject;
        failure.Code.Should().Be("SelectionTaken");
        failure.Message.Should().Contain("stands").And.Contain("stalls");
        (await PipelinePlanSnapshot.RowsAsync(connectionString)).Should().Be(rows);
    }

    [Fact]
    public async Task UpdatePipeline_ShouldRefuseAParameterNamedUrl_WhenItKeepsAPlannedPipelinesKey()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        await using var host = await StartAsync(connectionString, PlanSamples.Plan(PlanSamples.Stalls));
        await host.SyncedAsync();
        var planned = (await PipelinesAsync(host)).Single();
        var rows = await PipelinePlanSnapshot.RowsAsync(connectionString);

        var updated = await host.RunAsync<IRegistrationBroker, Result<PipelineModel>>(registry => registry.UpdatePipelineAsync(planned.Id,
            new() { Name = planned.Name, Scope = UrlParameter(PlanSamples.Stalls.Url), Schedules = [] }));

        updated.Should().BeOfType<Result<PipelineModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Validation);
        (await PipelinePlanSnapshot.RowsAsync(connectionString)).Should().Be(rows);
    }

    [Fact]
    public async Task Sync_ShouldInsertTheTargetsOwnPipeline_WhenAParameterNamedUrlWasAskedForAtItsAddress()
    {
        await using var connectionString = await SyncHost.CreateDatabaseAsync();
        var files = new InMemoryFiles(new FakeFilesOptions(), _clock);
        await using (var before = await StartAsync(connectionString, files))
        {
            var sourceId = (await before.SyncedAsync()).AcceptedContentSourceIds.Single();
            var declared = await before.RunAsync<IRegistrationBroker, Result<PipelineModel>>(registry => registry.DeclarePipelineAsync(
                new() { ContentSourceId = sourceId, Name = "Unrelated", Scope = UrlParameter(PlanSamples.Stalls.Url) }));
            declared.Should().BeOfType<Result<PipelineModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Validation);
        }

        await using var host = await StartAsync(connectionString, files, PlanSamples.Plan(PlanSamples.Stalls));
        var summary = await host.SyncedAsync();

        (summary.PipelineTargetsAdded, summary.PipelineTargetsUpdated).Should().Be((1, 0));
        (await PipelinesAsync(host)).Should().ContainSingle().Which.Name.Should().Be(PlanSamples.Stalls.Name);
    }

    /// <summary>Loads the package with a plan over the targets, if any, and the post and delivery lanes.</summary>
    private static void LoadWithPosts(IServiceCollection services, params PipelineTargetSpec[] targets)
    {
        PlanSamples.Load(services, targets.Length == 0 ? [] : [PlanSamples.Plan(targets)]);
        services.AddScfdPosts().AddScfdDelivery();
    }

    /// <summary>Saves a new page of the source and returns its post; without a run it is an import.</summary>
    private async Task<Guid> SaveAsync(
        SyncHost host,
        Guid sourceId,
        string path,
        Guid? runId)
    {
        var url = PlanSamples.Origin + path;
        var saved = await host.RunAsync<IPostBroker, Result<CaptureSaveResult>>(posts => posts.SaveCaptureAsync(sourceId, runId, new Capture
        {
            ExternalKey = path, Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = _clock.GetUtcNow(),
            Body = "text"u8.ToArray(), ContentProjection = path, HttpStatus = 200, ContentType = "text/html",
        }, PostStoreTests.Envelope(path, "text")));

        return saved.Should().BeOfType<Result<CaptureSaveResult>.Success>().Which.Value.Post.Id;
    }

    /// <summary>Subscribes a new tenant to a pipeline and returns the posts its live backfill brought.</summary>
    private static async Task<IReadOnlyList<Guid?>> BackfilledAsync(SyncHost host, Guid pipelineId)
    {
        var tenant = await ValueAsync(host, registry => registry.RegisterTenantAsync(new() { Slug = "market", Name = "Market" }));
        await using var scope = host.Services.CreateAsyncScope();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var subscribed = await delivery.SubscribeAsync(new() { TenantId = tenant.Id, PipelineId = pipelineId, BackfillModeType = BackfillModeType.Live });
        var subscription = subscribed.Should().BeOfType<Result<SubscriptionModel>.Success>().Which.Value;

        return [.. (await delivery.PullUntilAsync(subscription.Id, page => page.Data.Count >= 1, cursor: null, limit: 100)).Data.Select(item => item.PostId)];
    }

    /// <summary>Loads the release that drops the check from the plan of the stalls and from the adapter.</summary>
    private static void LoadWithoutCheck(IServiceCollection services)
    {
        PlanSamples.Load(services, PlanSamples.Plan(PlanSamples.Stalls with { Operations = [PlanSamples.Stalls.Operations[0]] }));
        services.UseReader(new PlanSamples.SiteAdapter { Types = [WorkType.Capture] }, PlanSamples.SourceKey);
        services.AddScfdEngine();
    }

    private static PipelineScope UrlParameter(string url)
    {
        return new() { Parameters = new Dictionary<string, string> { ["url"] = url } };
    }

    /// <summary>Changes every value a target's row holds, bar the route.</summary>
    private static PipelineTargetSpec Changed(PipelineTargetSpec target)
    {
        return target with
        {
            Name = target.Name + " (new)",
            Limits = target.Limits with { MaxPages = 9, MaxItems = 40, MaxRequests = 90, MaxBytes = 5_000 },
            Operations =
            [
                new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(4) },
                new() { Type = WorkType.Check, ModeType = ScheduleModeType.Cron, Cron = "0 4 * * *" },
            ],
        };
    }

    private Task<SyncHost> StartAsync(string connectionString, params PipelinePlanDeclaration[] plans)
    {
        return StartAsync(connectionString, null, plans);
    }

    private Task<SyncHost> StartAsync(
        string connectionString,
        InMemoryFiles? files,
        params PipelinePlanDeclaration[] plans)
    {
        return StartAsync(connectionString, files, services => PlanSamples.Load(services, plans));
    }

    private Task<SyncHost> StartAsync(
        string connectionString,
        InMemoryFiles? files,
        Action<IServiceCollection> configure)
    {
        return SyncHost.StartAsync(connectionString, olx: false, afisha: false, _clock, files, configure);
    }

    private static Task<IReadOnlyList<PipelineModel>> PipelinesAsync(SyncHost host)
    {
        return ValueAsync(host, registry => registry.GetAllPipelinesAsync());
    }

    private static Task UpdateAsync(
        SyncHost host,
        PipelineModel pipeline,
        PipelineUpdate update)
    {
        return ValueAsync(host, registry => registry.UpdatePipelineAsync(pipeline.Id, update));
    }

    private static async Task<T> ValueAsync<T>(SyncHost host, Func<IRegistrationBroker, Task<Result<T>>> call) where T : notnull
    {
        return await host.RunAsync(call) is Result<T>.Success success ? success.Value : throw new InvalidOperationException("The registry refused the call.");
    }

    /// <summary>Reads what the sync never writes on a standing row: ids, switches, threshold and due times.</summary>
    private static Task<string> ColumnsAsync(string connectionString, string filter = "true")
    {
        return ScalarAsync<string>(connectionString, $"""
            SELECT string_agg(concat_ws(' ', p.id, p.status, p.pause_reason_type, p.state_since, p.is_pinned, p.step_overrides, p.auto_off_after,
                p.failures_since, p.created_at, s.id, s.type, s.is_enabled, s.last_queued_at, s.next_due_at, s.created_at), E'\n' ORDER BY s.type)
            FROM scfd.pipelines p JOIN scfd.schedules s ON s.pipeline_id = p.id WHERE {filter}
            """);
    }

    private static Task ExecuteAsync(string connectionString, string sql)
    {
        return ContentStoreProbe.ExecuteAsync(connectionString, sql);
    }

    private static Task<T> ScalarAsync<T>(string connectionString, string sql)
    {
        return ContentStoreProbe.ScalarAsync<T>(connectionString, sql);
    }
}
