using System.Globalization;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Runtime.CompilerServices;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Scfd.Api.Configurations;
using Scfd.Api.Ocharo;
using Scfd.Api.Pipelines;
using Scfd.Api.Pipelines.Models;
using Scfd.Api.Pipelines.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Meta;
using Xunit.Abstractions;

namespace ScfdSources.Tests.E2E;

/// <summary>The <c>pipelines</c> host verb on the deployed host's own services, with no operator token.</summary>
/// <param name="log">The test's output, which carries the verb's lines of the <c>unpause-host</c> cases.</param>
public sealed class PipelinesVerbTests(ITestOutputHelper log)
{
    [Fact]
    public async Task Run_ShouldQueueACaptureRunAndPrintTheRunLine_WhenNoKindIsNamed()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);

        var run = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));

        run.Exit.Should().Be(0, run.Error);
        var line = LastLine(run.Output);
        line.GetProperty("pipelineId").GetGuid().Should().Be(pipelineId);
        line.GetProperty("type").GetString().Should().Be("capture");
        line.GetProperty("status").GetString().Should().Be("queued");

        var stored = (await RunsAsync(host.Services, pipelineId)).Should().ContainSingle().Subject;

        stored.Id.Should().Be(line.GetProperty("runId").GetGuid());
        (stored.Type, stored.Status).Should().Be((WorkType.Capture, RunStatus.Queued));
        run.Error.Should().Be(Lines($"capture run {stored.Id:D} queued for pipeline {pipelineId:D}", PipelinesVerb.WorkerOffWarning));
        run.Output.Should().Be(Lines($$"""{"pipelineId":"{{pipelineId:D}}","runId":"{{stored.Id:D}}","type":"capture","status":"queued","isWorkerEnabled":false}"""));
    }

    [Fact]
    public async Task Run_ShouldRefuseASecondRunOfAKind_WhenOneIsQueued()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        var first = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"), "--kind", "capture");

        var second = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"), "--kind", "CAPTURE");
        var again = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));
        var other = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"), "--kind", "refresh");

        first.Exit.Should().Be(0, first.Error);
        LastLine(first.Output).GetProperty("status").GetString().Should().Be("queued");
        foreach (var refused in new[] { second, again })
        {
            refused.Exit.Should().Be(1);
            refused.Error.Should().Be(Lines($"pipelines run: Pipeline {pipelineId:D} already has a capture run "
                + $"{LastLine(first.Output).GetProperty("runId").GetGuid():D} queued."));
            refused.Output.Should().BeEmpty();
        }
        other.Exit.Should().Be(0, "another kind is not blocked by the queued capture run");
        LastLine(other.Output).GetProperty("type").GetString().Should().Be("refresh");
        (await RunsAsync(host.Services, pipelineId)).Select(item => item.Type).Should().BeEquivalentTo([WorkType.Capture, WorkType.Refresh]);
    }

    [Fact]
    public async Task Run_ShouldRefuseUntilTheRunFinishes_WhenARunOfThatKindIsRunning()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        var first = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));
        string runId = LastLine(first.Output).GetProperty("runId").GetGuid().ToString("D");

        await SetStatusAsync(host.Services, runId, "running");
        var running = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));
        await SetStatusAsync(host.Services, runId, "completed");
        var finished = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));

        running.Exit.Should().Be(1);
        running.Error.Should().Contain("already has a capture run").And.Contain("running");
        finished.Exit.Should().Be(0, finished.Error);
        LastLine(finished.Output).GetProperty("runId").GetGuid().Should().NotBe(Guid.Parse(runId));
    }

    [Fact]
    public async Task Run_ShouldQueueOnlyOnePostPreviewCaptureRun_WhenOneIsAlreadyQueued()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);

        var first = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"), "--kind", "post_preview_capture");
        var second = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"), "--kind", "Post_Preview_Capture");
        var other = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"), "--kind", "capture");

        first.Exit.Should().Be(0, first.Error);
        var line = LastLine(first.Output);
        line.GetProperty("pipelineId").GetGuid().Should().Be(pipelineId);
        line.GetProperty("type").GetString().Should().Be("post_preview_capture");
        line.GetProperty("status").GetString().Should().Be("queued");
        second.Exit.Should().Be(1);
        second.Error.Should().Contain("pipelines run:").And.Contain("already has a post_preview_capture run").And.Contain("queued");
        second.Output.Should().BeEmpty();
        other.Exit.Should().Be(0, "another kind is not blocked by the queued Post Preview Capture run");

        var stored = await RunsAsync(host.Services, pipelineId);

        stored.Select(item => item.Type).Should().BeEquivalentTo([WorkType.PostPreviewCapture, WorkType.Capture]);
        stored.Single(item => item.Type == WorkType.PostPreviewCapture).Id.Should().Be(line.GetProperty("runId").GetGuid());
    }

    [Fact]
    public async Task Run_ShouldStartOnlyOnePostFollowUpCaptureRun_WhenOneIsAlreadyRunning()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);

        var first = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"), "--kind", "post_follow_up_capture");
        string runId = LastLine(first.Output).GetProperty("runId").GetGuid().ToString("D");
        await SetStatusAsync(host.Services, runId, "running");
        var second = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"), "--kind", "post_follow_up_capture");
        await SetStatusAsync(host.Services, runId, "completed");
        var again = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"), "--kind", "post_follow_up_capture");

        first.Exit.Should().Be(0, first.Error);
        LastLine(first.Output).GetProperty("type").GetString().Should().Be("post_follow_up_capture");

        var stored = (await RunsAsync(host.Services, pipelineId)).Should().Contain(item => item.Id.ToString("D") == runId).Subject;

        stored.Type.Should().Be(WorkType.PostFollowUpCapture);
        second.Exit.Should().Be(1);
        second.Error.Should().Contain("pipelines run:").And.Contain("already has a post_follow_up_capture run").And.Contain("running");
        second.Output.Should().BeEmpty();
        again.Exit.Should().Be(0, "a finished Post FollowUp Capture run does not block the next");
        LastLine(again.Output).GetProperty("runId").GetGuid().Should().NotBe(Guid.Parse(runId));
    }

    [Fact]
    public async Task PipelinesRun_ShouldExitOne_WhenTheRunFailedAtCreation()
    {
        await using var host = await StartAsync();
        Guid pipelineId;
        using (var scope = host.Services.CreateScope())
        {
            var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
            var olx = (await registry.GetAllContentSourcesAsync()).ValueOrThrow().Single(source => source.Url.IdnHost == "www.olx.uz");
            // A search of the source that its published discovery catalog does not list.
            pipelineId = (await registry.DeclarePipelineAsync(new()
            {
                ContentSourceId = olx.Id, Name = "Own search",
                Scope = new() { Url = "https://www.olx.uz/nedvizhimost/kvartiry/samarkand/" },
            })).ValueOrThrow().Id;
        }

        var run = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"), "--kind", "post_preview_capture");

        run.Exit.Should().Be(1, run.Output);
        run.Output.Should().BeEmpty();
        var failed = (await RunsAsync(host.Services, pipelineId)).Should().ContainSingle().Subject;
        failed.Status.Should().Be(RunStatus.Failed);
        run.Error.Should().Be(Lines($"pipelines run: post_preview_capture run {failed.Id:D} failed as it was created: This pipeline has no published discovery catalog."));
    }

    [Fact]
    public async Task Run_ShouldRefuse_WhenThePipelineDoesNotExist()
    {
        await using var host = await StartAsync();

        var run = await Run(host.Services, "run", "--pipeline", Guid.NewGuid().ToString("D"));

        run.Exit.Should().Be(1);
        run.Error.Should().Contain("pipelines run:");
        run.Output.Should().BeEmpty();
    }

    [Fact]
    public async Task Pace_ShouldSetTheHostsReadingPaceAndPrintTheHealthLine_WhenSelectedByKeyOrId()
    {
        await using var host = await StartAsync();
        await Ocharo(host.Services, "setup", "--publisher", "afisha");
        var afisha = (await OcharoContentSourcesAsync(host.Services)).Single(source => source.Url.IdnHost == "www.afisha.uz");

        var byLabel = await Run(host.Services, "pace", "--source", afisha.Key!.ToUpperInvariant(), "--ms", "15000");
        var byId = await Run(host.Services, "pace", "--source", afisha.Id.ToString("D"), "--ms", "1000");

        byLabel.Exit.Should().Be(0, byLabel.Error);
        var line = LastLine(byLabel.Output);
        line.GetProperty("contentSourceId").GetGuid().Should().Be(afisha.Id);
        line.GetProperty("host").GetString().Should().Be("www.afisha.uz");
        line.GetProperty("minDelayMs").GetInt32().Should().Be(15000);
        byId.Exit.Should().Be(0, byId.Error);
        LastLine(byId.Output).GetProperty("minDelayMs").GetInt32().Should().Be(1000);
        byLabel.Error.Should().Be(Lines($"{afisha.Key}: host www.afisha.uz reads at least 15000 ms apart, for every source on that host"));
        (await PaceAsync(host.Services, afisha)).Should().Be(1000);

        (await Run(host.Services, "pace", "--source", afisha.Key!, "--ms", "15000")).Exit.Should().Be(0);
        (await PaceAsync(host.Services, afisha)).Should().Be(15000);
    }

    [Theory]
    [InlineData("999")]
    [InlineData("60001")]
    public async Task Pace_ShouldRefuseAndKeepThePace_WhenTheValueIsOutOfRange(string ms)
    {
        await using var host = await StartAsync();
        await Ocharo(host.Services, "setup", "--publisher", "afisha");
        var afisha = (await OcharoContentSourcesAsync(host.Services)).Single(source => source.Url.IdnHost == "www.afisha.uz");
        var before = await PaceAsync(host.Services, afisha);

        var run = await Run(host.Services, "pace", "--source", afisha.Key!, "--ms", ms);

        run.Exit.Should().Be(1);
        run.Error.Should().Contain("pipelines pace:").And.Contain("1000");
        run.Output.Should().BeEmpty();
        (await PaceAsync(host.Services, afisha)).Should().Be(before);
    }

    [Fact]
    public async Task Pace_ShouldRefuse_WhenTheSourceIsUnknown()
    {
        await using var host = await StartAsync();
        await Ocharo(host.Services, "setup", "--publisher", "afisha");

        var source = await Run(host.Services, "pace", "--source", "site/nowhere.example", "--ms", "5000");

        source.Exit.Should().Be(1);
        source.Error.Should().Be(Lines("pipelines pace: No source matches 'site/nowhere.example'."));
    }

    [Fact]
    public async Task Schedule_ShouldReplaceOnlyTheNamedKindsScheduleAndKeepTheRest()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        await TuneAsync(host.Services, pipelineId);
        var before = await ReadAsync(host.Services, pipelineId);

        var run = await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", "capture", "--every", "15m");

        run.Exit.Should().Be(0, run.Error);

        var after = await ReadAsync(host.Services, pipelineId);
        var capture = after.Schedules.Single(schedule => schedule.Type == WorkType.Capture);
        (capture.ModeType, capture.Every, capture.Cron, capture.IsEnabled).Should().Be((ScheduleModeType.Interval, (TimeSpan?)TimeSpan.FromMinutes(15), (string?)null, true));
        capture.TimeZone.Should().Be(before.Schedules.Single(schedule => schedule.Type == WorkType.Capture).TimeZone);
        after.Schedules.Where(schedule => schedule.Type != WorkType.Capture).Should()
            .BeEquivalentTo(before.Schedules.Where(schedule => schedule.Type != WorkType.Capture), "the other schedules, stages included, stay as stored");
        after.Name.Should().Be("Afisha for the verb test").And.Be(before.Name);
        after.Scope.Should().BeEquivalentTo(before.Scope);
        after.Limits.Should().BeEquivalentTo(before.Limits);
        after.Limits.MaxPages.Should().Be(7);
        after.Steps.Should().BeEquivalentTo(before.Steps);
        after.Status.Should().Be(before.Status);
        after.Schedules.Single(schedule => schedule.Type == WorkType.PostFollowUpCapture).Stage!.BatchSize.Should().Be(17);

        var line = LastLine(run.Output);
        line.GetProperty("pipelineId").GetGuid().Should().Be(pipelineId);
        var printed = line.GetProperty("schedules").EnumerateArray().ToDictionary(item => item.GetProperty("type").GetString()!);
        printed.Keys.Should().BeEquivalentTo(after.Schedules.Select(schedule => System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(schedule.Type.ToString())));
        printed["capture"].GetProperty("modeType").GetString().Should().Be("interval");
        printed["capture"].GetProperty("every").GetString().Should().Be("15m");
        printed["capture"].GetProperty("cron").ValueKind.Should().Be(JsonValueKind.Null);
        printed["capture"].GetProperty("isEnabled").GetBoolean().Should().BeTrue();
        printed["check"].GetProperty("every").GetString().Should().Be("24h");
    }

    [Fact]
    public async Task Schedule_ShouldDisableARowWithOffAndAddAnIntervalRowForAKindWithoutOne()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        var before = await ReadAsync(host.Services, pipelineId);

        var off = await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", "check", "--every", "2h30m", "--off");
        var added = await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", "refresh", "--every", "01:00:00");

        off.Exit.Should().Be(0, off.Error);
        added.Exit.Should().Be(0, added.Error);

        var after = await ReadAsync(host.Services, pipelineId);
        var check = after.Schedules.Single(schedule => schedule.Type == WorkType.Check);
        (check.ModeType, check.Every, check.IsEnabled).Should().Be((ScheduleModeType.Interval, (TimeSpan?)TimeSpan.FromMinutes(150), false));
        var refresh = after.Schedules.Single(schedule => schedule.Type == WorkType.Refresh);
        (refresh.ModeType, refresh.Every, refresh.IsEnabled).Should().Be((ScheduleModeType.Interval, (TimeSpan?)TimeSpan.FromHours(1), true));
        after.Schedules.Single(schedule => schedule.Type == WorkType.Capture).Should()
            .BeEquivalentTo(before.Schedules.Single(schedule => schedule.Type == WorkType.Capture));
        after.Schedules.Should().HaveCount(before.Schedules.Count + 1);
        var printed = LastLine(added.Output).GetProperty("schedules").EnumerateArray().Single(item => item.GetProperty("type").GetString() == "check");
        printed.GetProperty("every").GetString().Should().Be("2h30m");
        printed.GetProperty("isEnabled").GetBoolean().Should().BeFalse("the line reads the saved pipeline");
    }

    [Fact]
    public async Task Schedule_ShouldKeepAnOffThroughASetup_WhenTheRowWasNeverOn()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        (await ReadAsync(host.Services, pipelineId)).Schedules.Should().OnlyContain(row => !row.IsEnabled && row.TurnedOffAtUtc == null, "the plan's rows start off");

        var off = await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", "capture", "--off");
        off.Exit.Should().Be(0, off.Error);
        await Ocharo(host.Services, "setup", "--publisher", "afisha", "--schedules");

        var stored = await ReadAsync(host.Services, pipelineId);
        stored.Schedules.Select(row => (row.Type, row.IsEnabled)).Should().Equal((WorkType.Capture, false), (WorkType.Check, true));
        stored.Schedules[0].TurnedOffAtUtc.Should().NotBeNull();
    }

    [Fact]
    public async Task Schedule_ShouldKeepWhatAnotherWriterSaves_WhileItRuns()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        await using var connection = new NpgsqlConnection(host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"]);
        await connection.OpenAsync();
        await using var held = await connection.BeginTransactionAsync();
        await ExecuteAsync("SELECT pg_advisory_xact_lock(hashtextextended('scfd:scheduler',0))");

        // The verb read what it needs before it waits; the auto-off and an operator's rename then commit first.
        var verb = Task.Run(() => Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", "check", "--every", "3h"));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (await ScalarAsync<long>(host.Services, "SELECT count(*) FROM pg_locks WHERE locktype='advisory' AND NOT granted "
            + "AND database=(SELECT oid FROM pg_database WHERE datname=current_database())") == 0)
            await Task.Delay(10, deadline.Token);
        await ExecuteAsync($"UPDATE scfd.schedules SET is_enabled=false,next_due_at=NULL WHERE type='capture' AND pipeline_id='{pipelineId}'");
        await ExecuteAsync($"UPDATE scfd.pipelines SET name='Renamed' WHERE id='{pipelineId}'");
        await held.CommitAsync();

        (await verb).Exit.Should().Be(0);
        var stored = await ReadAsync(host.Services, pipelineId);
        stored.Name.Should().Be("Renamed");
        stored.Schedules.Select(row => (row.Type, row.IsEnabled)).Should().Equal((WorkType.Capture, false), (WorkType.Check, true));
        stored.Schedules[1].Every.Should().Be(TimeSpan.FromHours(3));

        async Task ExecuteAsync(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection, held);
            await command.ExecuteNonQueryAsync();
        }
    }

    [Fact]
    public async Task Schedule_ShouldSaveOnlyTheStageRows_WhenPreviewAndFollowUpCaptureAreScheduled()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        await TuneAsync(host.Services, pipelineId);
        var before = await ReadAsync(host.Services, pipelineId);

        var postPreviewCapture = await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", "post_preview_capture", "--every", "1h");
        var postFollowUpCapture = await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", "post_follow_up_capture", "--every", "20m");

        postPreviewCapture.Exit.Should().Be(0, postPreviewCapture.Error);
        postFollowUpCapture.Exit.Should().Be(0, postFollowUpCapture.Error);
        postPreviewCapture.Error.Should().Contain("post_preview_capture of pipeline").And.Contain("runs every 1h");

        var after = await ReadAsync(host.Services, pipelineId);
        var saved = after.Schedules.Single(schedule => schedule.Type == WorkType.PostPreviewCapture);
        (saved.ModeType, saved.Every, saved.Cron, saved.IsEnabled).Should().Be((ScheduleModeType.Interval, (TimeSpan?)TimeSpan.FromHours(1), (string?)null, true));
        saved.Stage.Should().NotBeNull("a stage row carries its settings");
        var tuned = after.Schedules.Single(schedule => schedule.Type == WorkType.PostFollowUpCapture);
        (tuned.ModeType, tuned.Every, tuned.IsEnabled).Should().Be((ScheduleModeType.Interval, (TimeSpan?)TimeSpan.FromMinutes(20), true));
        tuned.Stage!.BatchSize.Should().Be(17, "the stored stage settings stay");
        after.Schedules.Where(schedule => schedule.Type is not (WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture)).Should()
            .BeEquivalentTo(before.Schedules.Where(schedule => schedule.Type is not (WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture)),
                "the other rows stay as stored");
        after.Name.Should().Be(before.Name);
        after.Scope.Should().BeEquivalentTo(before.Scope);
        after.Limits.Should().BeEquivalentTo(before.Limits);
        after.Status.Should().Be(before.Status);
        var printed = LastLine(postFollowUpCapture.Output).GetProperty("schedules").EnumerateArray().ToDictionary(item => item.GetProperty("type").GetString()!);
        printed.Keys.Should().BeEquivalentTo(after.Schedules.Select(schedule => System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(schedule.Type.ToString())));
        printed["post_preview_capture"].GetProperty("every").GetString().Should().Be("1h");
        printed["post_follow_up_capture"].GetProperty("every").GetString().Should().Be("20m");
        printed["post_follow_up_capture"].GetProperty("isEnabled").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Schedule_ShouldDisableOnlyThatStageRow_WhenOffNamesAStage()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", "post_preview_capture", "--every", "1h");
        await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", "post_follow_up_capture", "--every", "30m");

        var off = await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", "post_follow_up_capture", "--every", "45m", "--off");

        off.Exit.Should().Be(0, off.Error);
        off.Error.Should().Contain("post_follow_up_capture of pipeline").And.Contain("runs every 45m, off");

        var after = await ReadAsync(host.Services, pipelineId);
        var postFollowUpCapture = after.Schedules.Single(schedule => schedule.Type == WorkType.PostFollowUpCapture);
        (postFollowUpCapture.ModeType, postFollowUpCapture.Every, postFollowUpCapture.IsEnabled).Should().Be((ScheduleModeType.Interval, (TimeSpan?)TimeSpan.FromMinutes(45), false));
        after.Schedules.Single(schedule => schedule.Type == WorkType.PostPreviewCapture).IsEnabled.Should().BeTrue();
        var printed = LastLine(off.Output).GetProperty("schedules").EnumerateArray().Single(item => item.GetProperty("type").GetString() == "post_follow_up_capture");
        printed.GetProperty("isEnabled").GetBoolean().Should().BeFalse("the line reads the saved pipeline");
    }

    [Theory]
    [InlineData("post_preview_capture")]
    [InlineData("post_follow_up_capture")]
    public async Task Schedule_ShouldRefuseAStageNamingTheFix_WhenCaptureIsEnabled(string kind)
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        var before = await ReadAsync(host.Services, pipelineId);

        before.Schedules.Single(schedule => schedule.Type == WorkType.Capture).IsEnabled.Should().BeTrue();

        var run = await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", kind, "--every", "1h");

        run.Exit.Should().Be(1);
        run.Error.Should().Be(Lines($"pipelines schedule: Pipeline {pipelineId:D} has an enabled capture schedule, and a section runs either capture or "
            + $"the Post Preview Capture and Post FollowUp Capture stages; run `pipelines schedule --pipeline {pipelineId:D} --kind capture --off` first."));
        run.Output.Should().BeEmpty();
        (await ReadAsync(host.Services, pipelineId)).Should().BeEquivalentTo(before);
    }

    [Fact]
    public async Task Show_ShouldListACatalogWalk_WhenCaptureIsOffAndBothStagesAreOn()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        string id = pipelineId.ToString("D");

        var capture = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "capture", "--every", "6h", "--off");
        var postPreviewCapture = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "post_preview_capture", "--every", "1h");
        var postFollowUpCapture = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "post_follow_up_capture", "--every", "30m");
        var show = await Run(host.Services, "show", "--pipeline", id);

        foreach (var step in new[] { capture, postPreviewCapture, postFollowUpCapture, show })
            step.Exit.Should().Be(0, step.Error);
        var rows = LastLine(show.Output).GetProperty("schedules").EnumerateArray().ToDictionary(item => item.GetProperty("type").GetString()!);
        rows["capture"].GetProperty("isEnabled").GetBoolean().Should().BeFalse();
        foreach (var (kind, every) in new[] { ("post_preview_capture", "1h"), ("post_follow_up_capture", "30m") })
        {
            rows[kind].GetProperty("modeType").GetString().Should().Be("interval");
            rows[kind].GetProperty("every").GetString().Should().Be(every);
            rows[kind].GetProperty("isEnabled").GetBoolean().Should().BeTrue();
            rows[kind].TryGetProperty("nextDueAtUtc", out _).Should().BeTrue("show lists the next due time of a stage row too");
        }
        var stored = await ReadAsync(host.Services, pipelineId);

        stored.Schedules.Where(schedule => schedule.Type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture).Should().OnlyContain(schedule => schedule.IsEnabled);
    }

    [Theory]
    [InlineData("4m")]
    [InlineData("0:04:59")]
    [InlineData("-01:00:00")]
    public async Task Schedule_ShouldRefuseAndChangeNothing_WhenTheIntervalIsUnderFiveMinutes(string every)
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        var before = await ReadAsync(host.Services, pipelineId);

        var run = await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", "capture", "--every", every);

        run.Exit.Should().Be(1);
        run.Error.Should().Be(Lines("pipelines schedule: --every must be at least 5 minutes."));
        run.Output.Should().BeEmpty();
        (await ReadAsync(host.Services, pipelineId)).Should().BeEquivalentTo(before);
    }

    [Fact]
    public async Task Schedule_ShouldSaveAndPrintTheStageSettings_WhenTheStageFlagsAreGiven()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        string id = pipelineId.ToString("D");

        var postFollowUpCapture = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "post_follow_up_capture", "--every", "15s",
            "--batch", "50", "--gap-ms", "250", "--parallel", "4");
        var postPreviewCapture = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "post_preview_capture", "--every", "5m", "--walk", "full");

        postFollowUpCapture.Exit.Should().Be(0, postFollowUpCapture.Error);
        postFollowUpCapture.Error.Should().Be(Lines($"post_follow_up_capture of pipeline {id} runs every 15s, batch 50, gap 250 ms, parallel 4"));
        postPreviewCapture.Exit.Should().Be(0, postPreviewCapture.Error);
        postPreviewCapture.Error.Should().Be(Lines($"post_preview_capture of pipeline {id} runs every 5m, walk full, gap host pace"));

        var stored = (await ReadAsync(host.Services, pipelineId)).Schedules;
        var saved = stored.Single(schedule => schedule.Type == WorkType.PostFollowUpCapture);
        (saved.Every, saved.IsEnabled).Should().Be((TimeSpan.FromSeconds(15), true));
        (saved.Stage!.BatchSize, saved.Stage.GapMs, saved.Stage.Parallel).Should().Be((50, 250, 4));
        stored.Single(schedule => schedule.Type == WorkType.PostPreviewCapture).Stage!.WalkType.Should().Be(DiscoveryWalkType.Full);
        var rows = LastLine(postPreviewCapture.Output).GetProperty("schedules").EnumerateArray().ToDictionary(item => item.GetProperty("type").GetString()!);
        var postFollowUpCaptureStage = rows["post_follow_up_capture"].GetProperty("stage");
        postFollowUpCaptureStage.GetProperty("batch").GetInt32().Should().Be(50);
        postFollowUpCaptureStage.GetProperty("gapMs").GetInt32().Should().Be(250);
        postFollowUpCaptureStage.GetProperty("parallel").GetInt32().Should().Be(4);
        postFollowUpCaptureStage.GetProperty("walkType").GetString().Should().Be("resume");
        postFollowUpCaptureStage.GetProperty("isDisabled").GetBoolean().Should().BeFalse();
        rows["post_preview_capture"].GetProperty("stage").GetProperty("walkType").GetString().Should().Be("full");
        rows["post_preview_capture"].GetProperty("stage").GetProperty("gapMs").GetString().Should().Be("host");
        rows["post_preview_capture"].GetProperty("stage").GetProperty("parallel").GetInt32().Should().Be(1);
        rows["post_preview_capture"].GetProperty("every").GetString().Should().Be("5m");

        var show = await Run(host.Services, "show", "--pipeline", id);
        var shown = LastLine(show.Output).GetProperty("schedules").EnumerateArray().ToDictionary(item => item.GetProperty("type").GetString()!);
        shown["post_follow_up_capture"].GetProperty("stage").GetProperty("parallel").GetInt32().Should().Be(4);
        shown["post_preview_capture"].GetProperty("stage").GetProperty("walkType").GetString().Should().Be("full");
    }

    [Fact]
    public async Task Schedule_ShouldKeepOmittedSettingsAndClearTheGapOnGapHost()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        string id = pipelineId.ToString("D");
        await Run(host.Services, "schedule", "--pipeline", id, "--kind", "post_follow_up_capture", "--every", "1m", "--batch", "30", "--gap-ms", "500", "--parallel", "3");

        var later = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "post_follow_up_capture", "--every", "2m");

        later.Exit.Should().Be(0, later.Error);

        var kept = (await ReadAsync(host.Services, pipelineId)).Schedules.Single(schedule => schedule.Type == WorkType.PostFollowUpCapture);

        (kept.Every, kept.Stage!.BatchSize, kept.Stage.GapMs, kept.Stage.Parallel).Should().Be((TimeSpan.FromMinutes(2), 30, 500, 3));

        var cleared = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "post_follow_up_capture", "--every", "2m", "--gap-ms", "host");

        cleared.Exit.Should().Be(0, cleared.Error);
        cleared.Error.Should().Contain("gap host pace");

        var after = (await ReadAsync(host.Services, pipelineId)).Schedules.Single(schedule => schedule.Type == WorkType.PostFollowUpCapture);

        (after.Stage!.BatchSize, after.Stage.GapMs, after.Stage.Parallel).Should().Be((30, null, 3));
        LastLine(cleared.Output).GetProperty("schedules").EnumerateArray().Single(item => item.GetProperty("type").GetString() == "post_follow_up_capture")
            .GetProperty("stage").GetProperty("gapMs").GetString().Should().Be("host");
    }

    [Theory]
    [InlineData("post_follow_up_capture", "14s")]
    [InlineData("post_follow_up_capture", "0:00:14")]
    [InlineData("capture", "15s")]
    [InlineData("post_preview_capture", "15s")]
    public async Task Schedule_ShouldRefuse_WhenTheIntervalIsUnderTheKindsFloor(string kind, string every)
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        var before = await ReadAsync(host.Services, pipelineId);

        var run = await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", kind, "--every", every);

        run.Exit.Should().Be(1);
        run.Error.Should().Be(Lines("pipelines schedule: --every must be at least " + (kind == "post_follow_up_capture" ? "15 seconds." : "5 minutes.")));
        run.Output.Should().BeEmpty();
        (await ReadAsync(host.Services, pipelineId)).Should().BeEquivalentTo(before);
    }

    [Theory]
    [InlineData("post_follow_up_capture", "--batch", "501")]
    [InlineData("post_follow_up_capture", "--batch", "0")]
    [InlineData("post_follow_up_capture", "--parallel", "17")]
    [InlineData("post_follow_up_capture", "--parallel", "0")]
    [InlineData("post_follow_up_capture", "--gap-ms", "60001")]
    [InlineData("post_preview_capture", "--gap-ms", "60001")]
    public async Task Schedule_ShouldRefuseAndSaveNothing_WhenAStageValueIsOutOfRange(
        string kind,
        string flag,
        string value)
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        var before = await ReadAsync(host.Services, pipelineId);

        var run = await Run(host.Services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", kind, "--every", "1h", flag, value);

        run.Exit.Should().Be(1);
        run.Error.Should().Contain("pipelines schedule:");
        run.Output.Should().BeEmpty();
        (await ReadAsync(host.Services, pipelineId)).Should().BeEquivalentTo(before);
    }

    [Fact]
    public async Task Schedule_ShouldRefuse_WhenThePipelineDoesNotExist()
    {
        await using var host = await StartAsync();

        var run = await Run(host.Services, "schedule", "--pipeline", Guid.NewGuid().ToString("D"), "--kind", "capture", "--every", "1h");

        run.Exit.Should().Be(1);
        run.Error.Should().Contain("pipelines schedule:");
    }

    [Fact]
    public async Task Show_ShouldPrintEachRunsBytesAndTheLast24HoursTotalsWithoutOlderRuns()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        string id = pipelineId.ToString("D");
        await Run(host.Services, "run", "--pipeline", id, "--kind", "refresh");
        await Run(host.Services, "run", "--pipeline", id, "--kind", "capture");
        await SqlAsync(host.Services, "UPDATE scfd.runs SET requests=7,bytes=1500 WHERE pipeline_id=@id AND type='capture'", ("id", pipelineId));
        await SqlAsync(host.Services, "UPDATE scfd.runs SET requests=3,bytes=2500000000 WHERE pipeline_id=@id AND type='refresh'", ("id", pipelineId));
        await SqlAsync(host.Services,
            """
            INSERT INTO scfd.runs (id,pipeline_id,type,trigger_type,scheduled_for,status,requests,bytes,queued_at,started_at,finished_at)
            SELECT gen_random_uuid(),pipeline_id,'check','manual',now()-interval '30 hours','completed',100,999999,
                now()-interval '30 hours',now()-interval '30 hours',now()-interval '29 hours'
            FROM scfd.runs WHERE pipeline_id=@id AND type='capture'
            """, ("id", pipelineId));
        var before = DateTime.UtcNow;

        var show = await Run(host.Services, "show", "--pipeline", id);

        show.Exit.Should().Be(0, show.Error);
        var line = LastLine(show.Output);
        var stored = await RunsAsync(host.Services, pipelineId);

        stored.Should().HaveCount(3);
        var rows = line.GetProperty("runs").EnumerateArray().ToArray();
        rows.Should().HaveCount(3);
        foreach (var row in rows)
            row.GetProperty("bytes").GetInt64().Should().Be(stored.Single(item => item.Id == row.GetProperty("runId").GetGuid()).Bytes);
        rows.Select(row => row.GetProperty("bytes").GetInt64()).Should().BeEquivalentTo([1500L, 2_500_000_000L, 999_999L]);
        var last = line.GetProperty("last24h");
        last.GetProperty("since").GetDateTime().ToUniversalTime().Should().BeCloseTo(before.AddHours(-24), TimeSpan.FromMinutes(5));
        last.GetProperty("runs").GetInt64().Should().Be(2);
        last.GetProperty("requests").GetInt64().Should().Be(10);
        last.GetProperty("bytes").GetInt64().Should().Be(2_500_001_500L);
        var kinds = last.GetProperty("byType").EnumerateArray().ToDictionary(item => item.GetProperty("type").GetString()!);
        kinds.Keys.Should().BeEquivalentTo(["capture", "refresh"]);
        kinds["capture"].GetProperty("runs").GetInt64().Should().Be(1);
        kinds["capture"].GetProperty("requests").GetInt64().Should().Be(7);
        kinds["capture"].GetProperty("bytes").GetInt64().Should().Be(1500);
        kinds["refresh"].GetProperty("requests").GetInt64().Should().Be(3);
        kinds["refresh"].GetProperty("bytes").GetInt64().Should().Be(2_500_000_000L);
    }

    [Fact]
    public async Task Show_ShouldPrintOneLineWithTheStateAndNewestRunsAndWriteNothing()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        await TuneAsync(host.Services, pipelineId);
        await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"), "--kind", "refresh");
        await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"), "--kind", "capture");
        var before = await ReadAsync(host.Services, pipelineId);

        var show = await Run(host.Services, "show", "--pipeline", pipelineId.ToString("D"));
        var newest = await Run(host.Services, "show", "--pipeline", pipelineId.ToString("D"), "--runs", "1");
        var none = await Run(host.Services, "show", "--pipeline", pipelineId.ToString("D"), "--runs", "0");

        show.Exit.Should().Be(0, show.Error);
        show.Output.TrimEnd().Split('\n').Should().ContainSingle("the verb prints one JSON line");
        var line = LastLine(show.Output);
        line.GetProperty("pipelineId").GetGuid().Should().Be(pipelineId);
        line.GetProperty("name").GetString().Should().Be(before.Name);
        line.GetProperty("status").GetString().Should().Be("active");
        line.GetProperty("limits").GetProperty("maxPages").GetInt32().Should().Be(7);
        line.GetProperty("limits").GetProperty("maxItems").GetInt32().Should().Be(before.Limits.MaxItems!.Value);
        line.GetProperty("schedules").EnumerateArray().Select(item => item.GetProperty("type").GetString())
            .Should().BeEquivalentTo(before.Schedules.Select(schedule => System.Text.Json.JsonNamingPolicy.SnakeCaseLower.ConvertName(schedule.Type.ToString())));
        var runs = line.GetProperty("runs").EnumerateArray().ToArray();
        runs.Select(item => item.GetProperty("type").GetString()).Should().Equal("capture", "refresh");
        runs.Select(item => item.GetProperty("status").GetString()).Should().Equal("queued", "completed");
        runs[1].GetProperty("completionReasonType").GetString().Should().Be("no_items", "a refresh of an empty frontier ends at once");
        runs[1].GetProperty("finishedAtUtc").ValueKind.Should().Be(JsonValueKind.String);
        runs[0].GetProperty("completionReasonType").ValueKind.Should().Be(JsonValueKind.Null);
        runs[0].EnumerateObject().Select(property => property.Name).Should().Equal("runId", "type", "status", "fetchOutcomeType",
            "completionReasonType", "requests", "bytes", "captured", "newPosts", "failed", "startedAtUtc", "finishedAtUtc");
        show.Output.Should().NotContain("http", "no scope URL or address is printed");
        LastLine(newest.Output).GetProperty("runs").GetArrayLength().Should().Be(1);
        LastLine(none.Output).GetProperty("runs").GetArrayLength().Should().Be(0);
        (await ReadAsync(host.Services, pipelineId)).Should().BeEquivalentTo(before);
        (await RunsAsync(host.Services, pipelineId)).Should().HaveCount(2);
    }

    [Fact]
    public async Task Show_ShouldRefuse_WhenThePipelineDoesNotExist()
    {
        await using var host = await StartAsync();

        var show = await Run(host.Services, "show", "--pipeline", Guid.NewGuid().ToString("D"));

        show.Exit.Should().Be(1);
        show.Error.Should().Contain("pipelines show:");
        show.Output.Should().BeEmpty();
    }

    [Fact]
    public async Task AutoOff_ShouldSetOrClearThePipelinesOwnCountAndPrintTheLine()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        string id = pipelineId.ToString("D");

        var three = await Run(host.Services, "auto-off", "--pipeline", id, "--after", "3");

        three.Exit.Should().Be(0, three.Error);
        var line = LastLine(three.Output);
        line.GetProperty("pipelineId").GetGuid().Should().Be(pipelineId);
        line.EnumerateObject().Select(property => property.Name).Should().Equal("pipelineId", "autoOff");
        var autoOff = line.GetProperty("autoOff");
        autoOff.EnumerateObject().Select(property => property.Name).Should().Equal("after", "isFromDefault", "failures", "off");
        (autoOff.GetProperty("after").GetInt32(), autoOff.GetProperty("isFromDefault").GetBoolean(), autoOff.GetProperty("failures").GetInt32())
            .Should().Be((3, false, 0));
        autoOff.GetProperty("off").ValueKind.Should().Be(JsonValueKind.Null);
        three.Error.Should().Be(Lines($"pipeline {id} turns its collecting schedules off after 3 failed runs in a row; 0 so far"));
        (await ScalarAsync<int?>(host.Services, "SELECT auto_off_after FROM scfd.pipelines WHERE id=@id", ("id", pipelineId))).Should().Be(3);

        var never = await Run(host.Services, "auto-off", "--pipeline", id, "--after", "0");

        never.Exit.Should().Be(0, never.Error);
        LastLine(never.Output).GetProperty("autoOff").GetProperty("after").GetInt32().Should().Be(0);
        never.Error.Should().Be(Lines($"pipeline {id} never turns its collecting schedules off; 0 so far"));
        (await ScalarAsync<int?>(host.Services, "SELECT auto_off_after FROM scfd.pipelines WHERE id=@id", ("id", pipelineId))).Should().Be(0);

        var fallback = await Run(host.Services, "auto-off", "--pipeline", id, "--after", "default");

        fallback.Exit.Should().Be(0, fallback.Error);
        var cleared = LastLine(fallback.Output).GetProperty("autoOff");
        (cleared.GetProperty("after").GetInt32(), cleared.GetProperty("isFromDefault").GetBoolean()).Should().Be((10, true));
        fallback.Error.Should().Be(Lines($"pipeline {id} turns its collecting schedules off after 10 failed runs in a row (host default); 0 so far"));
        (await ScalarAsync<int?>(host.Services, "SELECT auto_off_after FROM scfd.pipelines WHERE id=@id", ("id", pipelineId))).Should().BeNull();
        (await ReadAsync(host.Services, pipelineId)).Schedules.Should().OnlyContain(schedule => schedule.IsEnabled || schedule.Type != WorkType.Capture,
            "setting the count never turns a row off");
    }

    [Fact]
    public async Task AutoOff_ShouldRefuse_WhenThePipelineDoesNotExist()
    {
        await using var host = await StartAsync();

        var run = await Run(host.Services, "auto-off", "--pipeline", Guid.NewGuid().ToString("D"), "--after", "3");

        run.Exit.Should().Be(1);
        run.Error.Should().Contain("pipelines auto-off:");
        run.Output.Should().BeEmpty();
    }

    [Fact]
    public async Task Show_ShouldPrintAutoOffAfterTheSchedulesWithTheFailuresInARow()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        string id = pipelineId.ToString("D");
        foreach (var _ in new[] { 1, 2 })
        {
            var queued = await Run(host.Services, "run", "--pipeline", id);
            await SetStatusAsync(host.Services, LastLine(queued.Output).GetProperty("runId").GetGuid().ToString("D"), "failed");
        }
        await Run(host.Services, "run", "--pipeline", id);

        var show = await Run(host.Services, "show", "--pipeline", id);

        show.Exit.Should().Be(0, show.Error);
        var line = LastLine(show.Output);
        line.EnumerateObject().Select(property => property.Name).Should().Equal("pipelineId", "name", "status", "pauseReasonType", "limits",
            "schedules", "autoOff", "last24h", "runs");
        var autoOff = line.GetProperty("autoOff");
        (autoOff.GetProperty("after").GetInt32(), autoOff.GetProperty("isFromDefault").GetBoolean(), autoOff.GetProperty("failures").GetInt32())
            .Should().Be((10, true, 2), "the queued run says nothing yet");
        autoOff.GetProperty("off").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Theory]
    [InlineData("capture")]
    [InlineData("post_preview_capture")]
    public async Task Schedule_ShouldClearTheAutoOffRecordAndSaySo_WhenARowIsTurnedOn(string kind)
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        string id = pipelineId.ToString("D");
        var queued = await Run(host.Services, "run", "--pipeline", id);
        var runId = LastLine(queued.Output).GetProperty("runId").GetGuid();
        await SetStatusAsync(host.Services, runId.ToString("D"), "failed");
        await SqlAsync(host.Services,
            """
            UPDATE scfd.schedules SET is_enabled=false,next_due_at=NULL WHERE pipeline_id=@id;
            UPDATE scfd.pipelines SET auto_off_at=now(),auto_off_run_id=@run,auto_off_failures=10,auto_off_reason='blocked' WHERE id=@id
            """, ("id", pipelineId), ("run", runId));

        var shown = LastLine((await Run(host.Services, "show", "--pipeline", id)).Output).GetProperty("autoOff");
        var off = shown.GetProperty("off");
        off.EnumerateObject().Select(property => property.Name).Should().Equal("atUtc", "runId", "failures", "reasonType");
        (off.GetProperty("runId").GetGuid(), off.GetProperty("failures").GetInt32(), off.GetProperty("reasonType").GetString())
            .Should().Be((runId, 10, "blocked"));
        off.GetProperty("atUtc").ValueKind.Should().Be(JsonValueKind.String);
        shown.GetProperty("failures").GetInt32().Should().Be(1);
        (await ReadAsync(host.Services, pipelineId)).AutoOff.Should().NotBeNull();

        var schedule = await Run(host.Services, "schedule", "--pipeline", id, "--kind", kind, "--every", "1h");

        schedule.Exit.Should().Be(0, schedule.Error);
        schedule.Error.Should().EndWith("; the automatic turn-off is cleared and its failed-run count starts again" + Environment.NewLine);
        (await ReadAsync(host.Services, pipelineId)).AutoOff.Should().BeNull();

        var after = LastLine((await Run(host.Services, "show", "--pipeline", id)).Output).GetProperty("autoOff");

        after.GetProperty("off").ValueKind.Should().Be(JsonValueKind.Null);
        after.GetProperty("failures").GetInt32().Should().Be(0, "the failed run was queued before the row was turned on");

        var again = await Run(host.Services, "schedule", "--pipeline", id, "--kind", kind, "--every", "2h");

        again.Error.Should().NotContain("automatic turn-off");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Run_ShouldPrintWorkerEnabledAndWarnOnlyWhenTheWorkerIsOff(bool isWorkerEnabled)
    {
        await using var host = await StartAsync(isWorkerEnabled);
        var pipelineId = await PipelineAsync(host.Services);

        var run = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));

        run.Exit.Should().Be(0, run.Error);
        var line = LastLine(run.Output);
        line.GetProperty("isWorkerEnabled").GetBoolean().Should().Be(isWorkerEnabled);
        line.GetProperty("status").GetString().Should().Be("queued", "the run is queued either way");
        if (isWorkerEnabled)
            run.Error.Should().NotContain("Scfd:Worker:Enabled");
        else
            run.Error.Should().Contain(PipelinesVerb.WorkerOffWarning);
    }

    [Fact]
    public async Task Cancel_ShouldCancelAQueuedRunAndRefuseAFinishedOrUnknownOne()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        var queued = await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));
        string runId = LastLine(queued.Output).GetProperty("runId").GetGuid().ToString("D");

        var cancel = await Run(host.Services, "cancel", "--run", runId);
        var again = await Run(host.Services, "cancel", "--run", runId);
        var unknown = await Run(host.Services, "cancel", "--run", Guid.NewGuid().ToString("D"));

        cancel.Exit.Should().Be(0, cancel.Error);
        var line = LastLine(cancel.Output);
        line.EnumerateObject().Select(property => property.Name).Should().Equal("runId", "pipelineId", "type", "status", "previousStatus");
        (line.GetProperty("status").GetString(), line.GetProperty("previousStatus").GetString(), line.GetProperty("pipelineId").GetGuid())
            .Should().Be(("cancelled", "queued", pipelineId));
        (await RunsAsync(host.Services, pipelineId)).Single().Status.Should().Be(RunStatus.Cancelled);
        cancel.Error.Should().Be(Lines($"capture run {runId} of pipeline {pipelineId:D} cancelled (was queued); its outstanding work is fenced"));
        again.Exit.Should().Be(1);
        again.Error.Should().Be(Lines($"pipelines cancel: Run {runId} is cancelled; only a queued, running or paused run can be cancelled."));
        again.Output.Should().BeEmpty();
        unknown.Exit.Should().Be(1);
        unknown.Error.Should().Be(Lines("pipelines cancel: The run was not found."));
        (await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"))).Exit.Should().Be(0, "a cancelled run no longer blocks the next");
    }

    [Fact]
    public async Task PauseAndResume_ShouldSetTheOperatorPauseAndRefuseAnUnknownPipeline()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        string id = pipelineId.ToString("D");

        var pause = await Run(host.Services, "pause", "--pipeline", id);

        pause.Exit.Should().Be(0, pause.Error);
        var paused = LastLine(pause.Output);
        (paused.GetProperty("status").GetString(), paused.GetProperty("pauseReasonType").GetString()).Should().Be(("paused", "operator"));
        (await ReadAsync(host.Services, pipelineId)).Status.Should().Be(PipelineStatus.Paused);
        pause.Error.Should().Be(Lines($"pipeline {id} is paused (operator)"));

        var resume = await Run(host.Services, "resume", "--pipeline", id);

        resume.Exit.Should().Be(0, resume.Error);
        var resumed = LastLine(resume.Output);
        resumed.GetProperty("status").GetString().Should().Be("active");
        resumed.GetProperty("pauseReasonType").ValueKind.Should().Be(JsonValueKind.Null);
        (await ReadAsync(host.Services, pipelineId)).Status.Should().Be(PipelineStatus.Active);
        resume.Error.Should().Be(Lines($"pipeline {id} is active"));

        var unknown = await Run(host.Services, "pause", "--pipeline", Guid.NewGuid().ToString("D"));

        unknown.Exit.Should().Be(1);
        unknown.Error.Should().Contain("pipelines pause:");
        unknown.Output.Should().BeEmpty();
    }

    [Fact]
    public async Task Active_ShouldListUnfinishedRunsOldestFirstAndWriteNothing()
    {
        await using var host = await StartAsync();
        await Ocharo(host.Services, "setup", "--publisher", "afisha", "--tenant", "isolation-check");
        var pipelineId = await PipelineAsync(host.Services);
        string id = pipelineId.ToString("D");
        (await Run(host.Services, "active")).Error.Should().Be(Lines("0 active run(s)"));
        var capture = LastLine((await Run(host.Services, "run", "--pipeline", id)).Output).GetProperty("runId").GetGuid();
        var check = LastLine((await Run(host.Services, "run", "--pipeline", id, "--kind", "check")).Output).GetProperty("runId").GetGuid();
        await SetStatusAsync(host.Services, check.ToString("D"), "running");
        await SqlAsync(host.Services, "UPDATE scfd.runs SET queued_at=now()-interval '2 hours' WHERE id=@id", ("id", check));
        var finished = LastLine((await Run(host.Services, "run", "--pipeline", id, "--kind", "refresh")).Output).GetProperty("runId").GetGuid();

        var all = await Run(host.Services, "active");

        all.Exit.Should().Be(0, all.Error);
        var runs = LastLine(all.Output).GetProperty("runs").EnumerateArray().ToArray();
        runs.Select(run => run.GetProperty("runId").GetGuid()).Should().Equal([check, capture], "oldest first, and the finished refresh is not listed");
        runs.Should().NotContain(run => run.GetProperty("runId").GetGuid() == finished);
        runs[0].EnumerateObject().Select(property => property.Name).Should().Equal("runId", "pipelineId", "type", "status", "triggerType",
            "queuedAtUtc", "startedAtUtc", "age");
        (runs[0].GetProperty("type").GetString(), runs[0].GetProperty("status").GetString(), runs[0].GetProperty("triggerType").GetString())
            .Should().Be(("check", "running", "manual"));
        runs[0].GetProperty("age").GetString().Should().StartWith("2h");
        all.Error.Should().Be(Lines(
            $"check run {check:D} of pipeline {id} running (manual), queued {runs[0].GetProperty("age").GetString()} ago",
            $"capture run {capture:D} of pipeline {id} queued (manual), queued {runs[1].GetProperty("age").GetString()} ago",
            "2 active run(s)"));
        (await RunsAsync(host.Services, pipelineId)).Should().HaveCount(3, "active writes nothing");
    }

    [Fact]
    public async Task Hosts_ShouldListEachHostLaneWithItsPauseAndNameAPausedOne()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));

        var open = await Run(host.Services, "hosts");

        open.Exit.Should().Be(0, open.Error);
        var lane = LastLine(open.Output).GetProperty("hosts").EnumerateArray()
            .Single(item => item.GetProperty("host").GetString() == "www.afisha.uz");
        lane.EnumerateObject().Select(property => property.Name).Should().Equal("host", "lane", "isPaused", "pausedUntilUtc",
            "consecutiveFailures", "lastChallengeType", "hostPausedUntilUtc", "retryAfterUntilUtc", "pauseReasonType", "queued", "running");
        lane.GetProperty("isPaused").GetBoolean().Should().BeFalse();
        lane.GetProperty("queued").GetInt32().Should().BeGreaterThan(0, "the queued capture run waits on the lane");

        await SqlAsync(host.Services,
            "UPDATE scfd.host_lane SET paused_until=now()+interval '2 hours',consecutive_failures=3,last_challenge_type='WaitingRoom' WHERE host_key='www.afisha.uz'");
        var paused = await Run(host.Services, "hosts");

        paused.Exit.Should().Be(0, paused.Error);
        var row = LastLine(paused.Output).GetProperty("hosts").EnumerateArray()
            .First(item => item.GetProperty("host").GetString() == "www.afisha.uz");
        (row.GetProperty("isPaused").GetBoolean(), row.GetProperty("consecutiveFailures").GetInt32(), row.GetProperty("lastChallengeType").GetString())
            .Should().Be((true, 3, "WaitingRoom"));
        row.GetProperty("pausedUntilUtc").ValueKind.Should().Be(JsonValueKind.String);
        paused.Error.Should().Contain("www.afisha.uz/").And.Contain("paused until").And.Contain("3 failure(s) in a row, last challenge WaitingRoom");
    }

    [Fact]
    public async Task Hosts_ShouldShowEveryLaneButProcessAsPaused_WhenTheHostIsPausedOrHasARetryAfter()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));
        // A capture run plans no processing item: copy it as a Processing run with a queued item.
        (await SqlAsync(host.Services, """
            INSERT INTO scfd.runs
            SELECT (jsonb_populate_record(r, jsonb_build_object('id', @processing::uuid, 'type', 'post_content_processing'))).*
            FROM scfd.runs r WHERE r.id=(SELECT run_id FROM scfd.work_item WHERE host_key='www.afisha.uz' AND state='queued' LIMIT 1);
            INSERT INTO scfd.host_lane(host_key,lane) VALUES('www.afisha.uz','process') ON CONFLICT DO NOTHING;
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,lane,target,due_at,not_before,created_at)
            SELECT gen_random_uuid(),@processing,pipeline_id,host_key,'process','process',target,now(),now(),now()
            FROM scfd.work_item WHERE host_key='www.afisha.uz' AND state='queued' LIMIT 1
            """, ("processing", Guid.NewGuid()))).Should().Be(3);
        (await SqlAsync(host.Services,
            "UPDATE scfd.host_state SET paused_until=now()+interval '2 hours',pause_reason='Challenge' WHERE host_key='www.afisha.uz'")).Should().Be(1);

        var paused = await Run(host.Services, "hosts");

        paused.Exit.Should().Be(0, paused.Error);
        var (row, process) = AfishaLanes(paused.Output);
        (row.GetProperty("isPaused").GetBoolean(), row.GetProperty("pauseReasonType").GetString()).Should().Be((true, "challenge"));
        row.GetProperty("hostPausedUntilUtc").ValueKind.Should().Be(JsonValueKind.String);
        row.GetProperty("pausedUntilUtc").ValueKind.Should().Be(JsonValueKind.Null, "the lane itself is not paused");
        (process.GetProperty("isPaused").GetBoolean(), process.GetProperty("pauseReasonType").GetString())
            .Should().Be((false, "challenge"), "the claim skips the host's pause for Post Content Processing, and the row still shows it");
        process.GetProperty("hostPausedUntilUtc").ValueKind.Should().Be(JsonValueKind.String);
        paused.Error.Should().Contain("www.afisha.uz paused until").And.Contain("by the host's pause (challenge), every lane but process");
        paused.Error.Should().Contain(PausedSummary(paused.Output));

        await SqlAsync(host.Services,
            "UPDATE scfd.host_state SET paused_until=NULL,pause_reason=NULL,retry_after_until=now()+interval '10 minutes' WHERE host_key='www.afisha.uz'");
        var waiting = await Run(host.Services, "hosts");

        waiting.Exit.Should().Be(0, waiting.Error);
        var (retry, processing) = AfishaLanes(waiting.Output);
        retry.GetProperty("isPaused").GetBoolean().Should().BeTrue("the claim waits out the host's Retry-After");
        retry.GetProperty("retryAfterUntilUtc").ValueKind.Should().Be(JsonValueKind.String);
        retry.GetProperty("hostPausedUntilUtc").ValueKind.Should().Be(JsonValueKind.Null);
        processing.GetProperty("isPaused").GetBoolean().Should().BeFalse("the claim skips the host's Retry-After for Post Content Processing");
        processing.GetProperty("retryAfterUntilUtc").ValueKind.Should().Be(JsonValueKind.String);
        waiting.Error.Should().Contain("by the host's Retry-After, every lane but process");
        waiting.Error.Should().Contain(PausedSummary(waiting.Output));

        static (JsonElement Lane, JsonElement Process) AfishaLanes(string output)
        {
            var rows = LastLine(output).GetProperty("hosts").EnumerateArray()
                .Where(item => item.GetProperty("host").GetString() == "www.afisha.uz").ToArray();

            return (rows.First(item => item.GetProperty("lane").GetString() != "process"),
                rows.Single(item => item.GetProperty("lane").GetString() == "process"));
        }

        static string PausedSummary(string output)
        {
            var rows = LastLine(output).GetProperty("hosts").EnumerateArray().ToArray();

            return $"{rows.Length} host lane(s), {rows.Count(item => item.GetProperty("isPaused").GetBoolean())} paused";
        }
    }

    [Fact]
    public async Task Hosts_ShouldCountCaptureItemsInAProcessLaneAsHeld_WhenTheHostIsPaused()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));
        // A policy may name a capture step's lane "process"; its items stay the capture run's, held by its pause.
        (await SqlAsync(host.Services, """
            INSERT INTO scfd.host_lane(host_key,lane) VALUES('www.afisha.uz','process') ON CONFLICT DO NOTHING;
            UPDATE scfd.work_item SET lane='process' WHERE host_key='www.afisha.uz'
            """)).Should().BeGreaterThan(1);
        (await SqlAsync(host.Services,
            "UPDATE scfd.host_state SET paused_until=now()+interval '2 hours',pause_reason='Challenge' WHERE host_key='www.afisha.uz'")).Should().Be(1);

        var paused = await Run(host.Services, "hosts");
        log.WriteLine($"hosts (capture items in a lane named process, host paused): exit {paused.Exit}\n{paused.Error}{paused.Output}");

        paused.Exit.Should().Be(0, paused.Error);
        var row = LastLine(paused.Output).GetProperty("hosts").EnumerateArray().Single(item => item.GetProperty("host").GetString() == "www.afisha.uz");
        (row.GetProperty("lane").GetString(), row.GetProperty("isPaused").GetBoolean()).Should().Be(("process", true),
            "the claim holds a capture run's items whatever their lane is named");
        paused.Error.Should().Contain("www.afisha.uz paused until").And.Contain("by the host's pause (challenge)").And.NotContain("every lane but");
    }

    [Fact]
    public async Task Hosts_ShouldNotCountFinishedCaptureItemsAsHeld_WhenOnlyProcessingIsQueued()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));
        // Finished capture items in the process lane plus one queued processing item: the claim judges claimable ones.
        (await SqlAsync(host.Services, """
            INSERT INTO scfd.host_lane(host_key,lane) VALUES('www.afisha.uz','process') ON CONFLICT DO NOTHING;
            UPDATE scfd.work_item SET lane='process',state='done',finished_at=now(),lease_owner=NULL,lease_until=NULL WHERE host_key='www.afisha.uz';
            INSERT INTO scfd.runs
            SELECT (jsonb_populate_record(r, jsonb_build_object('id', @processing::uuid, 'type', 'post_content_processing'))).*
            FROM scfd.runs r WHERE r.id=(SELECT run_id FROM scfd.work_item WHERE host_key='www.afisha.uz' LIMIT 1);
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,lane,target,due_at,not_before,created_at)
            SELECT gen_random_uuid(),@processing,pipeline_id,host_key,'process','process',target,now(),now(),now()
            FROM scfd.work_item WHERE host_key='www.afisha.uz' AND state='done' LIMIT 1
            """, ("processing", Guid.NewGuid()))).Should().BeGreaterThan(2);
        (await SqlAsync(host.Services,
            "UPDATE scfd.host_state SET paused_until=now()+interval '2 hours',pause_reason='Challenge' WHERE host_key='www.afisha.uz'")).Should().Be(1);

        var paused = await Run(host.Services, "hosts");
        log.WriteLine($"hosts (finished capture items and queued processing in lane process, host paused): exit {paused.Exit}\n{paused.Error}{paused.Output}");

        paused.Exit.Should().Be(0, paused.Error);
        var row = LastLine(paused.Output).GetProperty("hosts").EnumerateArray()
            .Single(item => item.GetProperty("host").GetString() == "www.afisha.uz" && item.GetProperty("lane").GetString() == "process");
        (row.GetProperty("isPaused").GetBoolean(), row.GetProperty("pauseReasonType").GetString()).Should().Be((false, "challenge"),
            "the claim takes the queued Post Content Processing item past the host's pause, and finished items are never claimed");
        paused.Error.Should().NotContain("by the host's pause (challenge)");
    }

    [Fact]
    public async Task UnpauseHost_ShouldLiftEveryPauseAndPrintTheOldValues_WhenTheHostIsPaused()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));
        await SqlAsync(host.Services, """
            UPDATE scfd.host_lane SET paused_until=now()+interval '2 hours',consecutive_failures=3,last_challenge_type='WaitingRoom' WHERE host_key='www.afisha.uz';
            UPDATE scfd.host_state SET paused_until=now()+interval '2 hours',pause_reason='Challenge',retry_after_until=now()+interval '10 minutes'
            WHERE host_key='www.afisha.uz'
            """);

        var lifted = await Run(host.Services, "unpause-host", "www.afisha.uz");
        log.WriteLine($"unpause-host www.afisha.uz (paused): exit {lifted.Exit}\n{lifted.Error}{lifted.Output}");

        lifted.Exit.Should().Be(0, lifted.Error);
        var line = LastLine(lifted.Output);
        line.EnumerateObject().Select(property => property.Name).Should().Equal("host", "lane", "wasPaused", "before", "cleared");
        (line.GetProperty("host").GetString(), line.GetProperty("lane").ValueKind, line.GetProperty("wasPaused").GetBoolean())
            .Should().Be(("www.afisha.uz", JsonValueKind.Null, true));
        var before = line.GetProperty("before");
        var lane = before.GetProperty("lanes").EnumerateArray().First();
        var name = lane.GetProperty("lane").GetString();
        lane.GetProperty("pausedUntilUtc").ValueKind.Should().Be(JsonValueKind.String);
        (lane.GetProperty("consecutiveFailures").GetInt32(), lane.GetProperty("lastChallengeType").GetString()).Should().Be((3, "WaitingRoom"));
        (before.GetProperty("hostPausedUntilUtc").ValueKind, before.GetProperty("retryAfterUntilUtc").ValueKind, before.GetProperty("pauseReasonType").GetString())
            .Should().Be((JsonValueKind.String, JsonValueKind.String, "challenge"));
        line.GetProperty("cleared").EnumerateArray().Select(item => item.GetString()).Should()
            .Contain([$"{name}.pausedUntilUtc", $"{name}.consecutiveFailures", "hostPausedUntilUtc", "retryAfterUntilUtc", "pauseReasonType"]);
        lifted.Error.Should().Contain($"www.afisha.uz/{name}: cleared the lane's pause until")
            .And.Contain("and 3 failure(s) in a row (last challenge WaitingRoom, kept)")
            .And.Contain("www.afisha.uz: cleared the host's pause until")
            .And.Contain("www.afisha.uz: cleared the host's Retry-After until")
            .And.Contain("www.afisha.uz: cleared the host's pause reason (challenge)")
            .And.Contain("www.afisha.uz: pause lifted on every lane and the host; the next claim may proceed");
        (await ScalarAsync<long>(host.Services, """
            SELECT count(*) FROM scfd.host_lane WHERE host_key='www.afisha.uz' AND (paused_until IS NOT NULL OR consecutive_failures<>0)
            """)).Should().Be(0);

        var open = await Run(host.Services, "hosts");

        open.Exit.Should().Be(0, open.Error);
        LastLine(open.Output).GetProperty("hosts").EnumerateArray().Where(item => item.GetProperty("host").GetString() == "www.afisha.uz")
            .Should().NotBeEmpty().And.OnlyContain(item => !item.GetProperty("isPaused").GetBoolean());
    }

    [Fact]
    public async Task UnpauseHost_ShouldRefuse_WhenTheEngineNeverPlannedWorkForTheHost()
    {
        await using var host = await StartAsync();
        await PipelineAsync(host.Services);

        var unknown = await Run(host.Services, "unpause-host", "no-such.example");
        log.WriteLine($"unpause-host no-such.example: exit {unknown.Exit}\n{unknown.Error}{unknown.Output}");

        unknown.Exit.Should().Be(1);
        unknown.Output.Should().BeEmpty();
        unknown.Error.Should().Contain("pipelines unpause-host: No host 'no-such.example': the engine has planned no work for it.");
    }

    [Fact]
    public async Task UnpauseHost_ShouldSaySoAndExitZero_WhenNothingIsPaused()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));

        var idle = await Run(host.Services, "unpause-host", "www.afisha.uz");
        log.WriteLine($"unpause-host www.afisha.uz (nothing paused): exit {idle.Exit}\n{idle.Error}{idle.Output}");

        idle.Exit.Should().Be(0, idle.Error);
        var line = LastLine(idle.Output);
        line.GetProperty("wasPaused").GetBoolean().Should().BeFalse();
        line.GetProperty("cleared").GetArrayLength().Should().Be(0);
        line.GetProperty("before").GetProperty("lanes").GetArrayLength().Should().BeGreaterThan(0);
        idle.Error.Should().Contain("www.afisha.uz: nothing paused on every lane or the host; nothing to lift");
    }

    [Fact]
    public async Task UnpauseHost_ShouldClearOnlyThatLaneAndTheHost_WhenALaneIsNamed()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));
        var lane = await ScalarAsync<string>(host.Services, "SELECT min(lane) FROM scfd.work_item WHERE host_key='www.afisha.uz'");
        await SqlAsync(host.Services, """
            INSERT INTO scfd.host_lane(host_key,lane) VALUES('www.afisha.uz','process') ON CONFLICT DO NOTHING;
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,lane,target,due_at,not_before,created_at)
            SELECT gen_random_uuid(),run_id,pipeline_id,host_key,'process','process',target,now(),now(),now()
            FROM scfd.work_item WHERE host_key='www.afisha.uz' AND state='queued' LIMIT 1;
            UPDATE scfd.host_lane SET paused_until=now()+interval '2 hours',consecutive_failures=2 WHERE host_key='www.afisha.uz';
            UPDATE scfd.host_state SET paused_until=now()+interval '2 hours',pause_reason='Challenge' WHERE host_key='www.afisha.uz'
            """);

        var one = await Run(host.Services, "unpause-host", "www.afisha.uz", "--lane", lane!);
        log.WriteLine($"unpause-host www.afisha.uz --lane {lane}: exit {one.Exit}\n{one.Error}{one.Output}");

        one.Exit.Should().Be(0, one.Error);
        var line = LastLine(one.Output);
        (line.GetProperty("lane").GetString(), line.GetProperty("wasPaused").GetBoolean()).Should().Be((lane, true));
        line.GetProperty("before").GetProperty("lanes").EnumerateArray().Select(item => item.GetProperty("lane").GetString()).Should().Equal(lane);
        line.GetProperty("cleared").EnumerateArray().Select(item => item.GetString()).Should()
            .Equal($"{lane}.pausedUntilUtc", $"{lane}.consecutiveFailures", "hostPausedUntilUtc", "pauseReasonType");
        one.Error.Should().Contain($"www.afisha.uz: pause lifted on lane {lane} and the host");
        var rows = LastLine((await Run(host.Services, "hosts")).Output).GetProperty("hosts").EnumerateArray()
            .Where(item => item.GetProperty("host").GetString() == "www.afisha.uz").ToDictionary(item => item.GetProperty("lane").GetString()!);
        rows[lane!].GetProperty("isPaused").GetBoolean().Should().BeFalse();
        (rows["process"].GetProperty("isPaused").GetBoolean(), rows["process"].GetProperty("consecutiveFailures").GetInt32())
            .Should().Be((true, 2), "the lane the verb did not name keeps its pause");

        var missing = await Run(host.Services, "unpause-host", "www.afisha.uz", "--lane", "no-such-lane");
        log.WriteLine($"unpause-host www.afisha.uz --lane no-such-lane: exit {missing.Exit}\n{missing.Error}{missing.Output}");

        missing.Exit.Should().Be(1);
        missing.Error.Should().Contain("pipelines unpause-host: Host 'www.afisha.uz' has no lane 'no-such-lane'.");
    }

    [Fact]
    public async Task Schedule_ShouldSetACronRowInItsZoneAndKeepItThroughOffAndOn()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        string id = pipelineId.ToString("D");
        var before = await ReadAsync(host.Services, pipelineId);

        var cron = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "check", "--cron", "0 1,7,13,19 * * *", "--tz", "Asia/Tashkent");

        cron.Exit.Should().Be(0, cron.Error);
        cron.Error.Should().Contain("check of pipeline").And.Contain("runs on cron '0 1,7,13,19 * * *' in Asia/Tashkent");
        var printed = LastLine(cron.Output).GetProperty("schedules").EnumerateArray().Single(item => item.GetProperty("type").GetString() == "check");
        printed.EnumerateObject().Select(property => property.Name).Should().Equal("type", "modeType", "every", "cron", "timeZone", "isEnabled",
            "nextDueAtUtc", "stage");
        (printed.GetProperty("modeType").GetString(), printed.GetProperty("cron").GetString(), printed.GetProperty("timeZone").GetString())
            .Should().Be(("cron", "0 1,7,13,19 * * *", "Asia/Tashkent"));
        printed.GetProperty("every").ValueKind.Should().Be(JsonValueKind.Null);

        var off = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "check", "--off");

        off.Exit.Should().Be(0, off.Error);
        off.Error.Should().Contain("runs on cron '0 1,7,13,19 * * *' in Asia/Tashkent, off");
        var stored = (await ReadAsync(host.Services, pipelineId)).Schedules.Single(schedule => schedule.Type == WorkType.Check);
        (stored.ModeType, stored.Cron, stored.TimeZone, stored.Every, stored.IsEnabled)
            .Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", "Asia/Tashkent", (TimeSpan?)null, false), "--off alone keeps the cron and its zone");

        var on = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "check", "--on");

        on.Exit.Should().Be(0, on.Error);
        var after = await ReadAsync(host.Services, pipelineId);
        var check = after.Schedules.Single(schedule => schedule.Type == WorkType.Check);
        (check.ModeType, check.Cron, check.TimeZone, check.IsEnabled).Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", "Asia/Tashkent", true));
        check.NextDueAtUtc.Should().BeNull("a cadence change clears the slot until the scheduler's next tick");
        after.Schedules.Where(schedule => schedule.Type != WorkType.Check).Should()
            .BeEquivalentTo(before.Schedules.Where(schedule => schedule.Type != WorkType.Check), "the other rows stay as stored");

        var tick = DateTimeOffset.UtcNow;
        await using (var scope = host.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ScfdEngine>().QueueDueAsync();
        var ticked = (await ReadAsync(host.Services, pipelineId)).Schedules.Single(schedule => schedule.Type == WorkType.Check);

        ticked.NextDueAtUtc.Should().NotBeNull("the scheduler's tick sets the cleared slot from the cron and its zone");
        ticked.NextDueAtUtc!.Value.Should().BeOnOrAfter(tick.AddSeconds(-1));
    }

    [Fact]
    public async Task Schedule_ShouldKeepAnIntervalRowOnOffAndRefuseAMissingRowWithoutACadence()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        string id = pipelineId.ToString("D");
        await Run(host.Services, "schedule", "--pipeline", id, "--kind", "check", "--every", "2h30m");

        var off = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "check", "--off");
        var missing = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "refresh", "--on");

        off.Exit.Should().Be(0, off.Error);
        off.Error.Should().Contain("runs every 2h30m, off");
        var check = (await ReadAsync(host.Services, pipelineId)).Schedules.Single(schedule => schedule.Type == WorkType.Check);
        (check.ModeType, check.Every, check.IsEnabled).Should().Be((ScheduleModeType.Interval, (TimeSpan?)TimeSpan.FromMinutes(150), false));
        missing.Exit.Should().Be(1);
        missing.Error.Should().Be(Lines($"pipelines schedule: Pipeline {id} has no refresh schedule to turn on; give --every or --cron."));
        (await Run(host.Services, "schedule", "--pipeline", id, "--kind", "refresh", "--off")).Error.Should()
            .Be(Lines($"pipelines schedule: Pipeline {id} has no refresh schedule to turn off; give --every or --cron."));
        missing.Output.Should().BeEmpty();
        (await ReadAsync(host.Services, pipelineId)).Schedules.Should().NotContain(schedule => schedule.Type == WorkType.Refresh);
    }

    [Fact]
    public async Task Schedule_ShouldKeepTheStoredZoneAndAcceptAStageCron_WhenNoZoneIsGiven()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        string id = pipelineId.ToString("D");
        await Run(host.Services, "schedule", "--pipeline", id, "--kind", "capture", "--off");
        string zone = (await ReadAsync(host.Services, pipelineId)).Schedules.Single(schedule => schedule.Type == WorkType.Capture).TimeZone;

        var capture = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "capture", "--cron", "0 */6 * * *", "--off");
        var stage = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "post_preview_capture", "--cron", "30 2 * * *", "--tz", "UTC");

        capture.Exit.Should().Be(0, capture.Error);
        stage.Exit.Should().Be(0, stage.Error);
        var after = await ReadAsync(host.Services, pipelineId);
        var row = after.Schedules.Single(schedule => schedule.Type == WorkType.Capture);
        (row.ModeType, row.Cron, row.IsEnabled).Should().Be((ScheduleModeType.Cron, "0 */6 * * *", false));
        row.TimeZone.Should().Be(zone, "a cron with no --tz reads in the row's stored zone");
        var preview = after.Schedules.Single(schedule => schedule.Type == WorkType.PostPreviewCapture);
        (preview.ModeType, preview.Cron, preview.TimeZone, preview.IsEnabled).Should().Be((ScheduleModeType.Cron, "30 2 * * *", "UTC", true));
        preview.Stage.Should().NotBeNull("a stage row keeps its settings");
    }

    [Theory]
    [InlineData("schedule", "--pipeline", "5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11", "--kind", "capture", "--cron", "every day")]
    [InlineData("schedule", "--pipeline", "5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11", "--kind", "capture", "--cron", "0 25 * * *")]
    [InlineData("schedule", "--pipeline", "5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11", "--kind", "capture", "--cron", "0 1 * * *", "--tz", "Mars/Olympus")]
    [InlineData("schedule", "--pipeline", "5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11", "--kind", "capture", "--cron", "0 1 * * *", "--every", "1h")]
    [InlineData("schedule", "--pipeline", "5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11", "--kind", "capture", "--cron", "0 1 * * *", "--cron", "0 2 * * *")]
    public async Task Schedule_ShouldReportAUsageError_WhenTheCronZoneOrCadenceIsInvalid(params string[] arguments)
    {
        await using var services = new ServiceCollection().BuildServiceProvider();

        var run = await Run(services, arguments);

        run.Exit.Should().Be(2);
        run.Error.Should().Contain("Usage: pipelines").And.Contain("--cron");
        run.Output.Should().BeEmpty();
    }

    [Theory]
    [InlineData("1h", 3600)]
    [InlineData("15m", 900)]
    [InlineData("2h30m", 9000)]
    [InlineData("1d", 86400)]
    [InlineData("1D2H", 93600)]
    [InlineData("90s", 90)]
    [InlineData("01:00:00", 3600)]
    [InlineData("1.00:00:00", 86400)]
    public void TryParseDuration_ShouldReadTheValue_WhenItIsInUnitsOrTimeSpanForm(string text, int seconds)
    {
        PipelinesRequest.TryParseDuration(text, out var duration).Should().BeTrue();
        duration.Should().Be(TimeSpan.FromSeconds(seconds));
    }

    [Theory]
    [InlineData("")]
    [InlineData("15")]
    [InlineData("m15")]
    [InlineData("1h 30m")]
    [InlineData("0m")]
    [InlineData("1x")]
    [InlineData("99999999999h")]
    public void TryParseDuration_ShouldReturnFalse_WhenTheTextIsNotADuration(string text)
    {
        PipelinesRequest.TryParseDuration(text, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("list")]
    [InlineData("run")]
    [InlineData("run --kind capture")]
    [InlineData("run --pipeline not-a-guid")]
    [InlineData("run --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind sweep")]
    [InlineData("run --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind")]
    [InlineData("run --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11")]
    [InlineData("run --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --ms 5000")]
    [InlineData("pace")]
    [InlineData("pace --source page/www.afisha.uz")]
    [InlineData("pace --ms 15000")]
    [InlineData("pace --source page/www.afisha.uz --ms fast")]
    [InlineData("pace --source page/www.afisha.uz --ms -5")]
    [InlineData("pace --source page/www.afisha.uz --ms 15000 --kind capture")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --every 1h")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture --every soon")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture --every 1h --off --off")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind sweep --every 1h")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind post_content_processing --every 1h")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind post_follow_up_capture --every 1h --walk full")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture --every 1h --walk full")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind post_preview_capture --every 1h --walk sideways")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind post_preview_capture --every 1h --batch 5")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture --every 1h --batch 5")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind post_preview_capture --every 1h --parallel 2")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture --every 1h --parallel 2")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture --every 1h --gap-ms 100")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind post_follow_up_capture --every 1h --gap-ms fast")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind post_follow_up_capture --every 1h --gap-ms -5")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind post_follow_up_capture --every 1h --batch many")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind post_follow_up_capture --every 1h --parallel 2 --parallel 3")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind post_follow_up_capture --every 1h --parallel")]
    [InlineData("show --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --batch 5")]
    [InlineData("auto-off")]
    [InlineData("auto-off --after 3")]
    [InlineData("auto-off --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11")]
    [InlineData("auto-off --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --after -1")]
    [InlineData("auto-off --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --after 1001")]
    [InlineData("auto-off --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --after many")]
    [InlineData("auto-off --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --after 3 --kind capture")]
    [InlineData("show")]
    [InlineData("show --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --runs 21")]
    [InlineData("show --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --runs many")]
    [InlineData("show --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --off")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture --every 1h --tz UTC")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture --off --on")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture --on --on")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind post_preview_capture --walk full")]
    [InlineData("run --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --on")]
    [InlineData("cancel")]
    [InlineData("cancel --run not-a-guid")]
    [InlineData("cancel --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11")]
    [InlineData("cancel --run 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture")]
    [InlineData("pause")]
    [InlineData("pause --run 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11")]
    [InlineData("resume --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture")]
    [InlineData("active --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11")]
    [InlineData("hosts --runs 3")]
    [InlineData("unpause-host --host www.afisha.uz")]
    [InlineData("unpause-host")]
    [InlineData("unpause-host --lane capture")]
    [InlineData("unpause-host www.afisha.uz --lane")]
    [InlineData("unpause-host www.afisha.uz --tenant ocharo")]
    [InlineData("unpause-host www.afisha.uz www.olx.uz")]
    [InlineData("unpause-host www.afisha.uz --lane a --lane b")]
    public async Task Usage_ShouldBeAnsweredBeforeAnyServiceIsResolved_WhenArgumentsAreInvalid(string commandLine)
    {
        await using var services = new ServiceCollection().BuildServiceProvider();

        var run = await Run(services, commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        run.Exit.Should().Be(2);
        run.Error.Should().Contain("Usage: pipelines");
        run.Output.Should().BeEmpty();
    }

    [Fact]
    public async Task Usage_ShouldPrintTheWholeUsageText_WhenNoCommandIsGiven()
    {
        await using var services = new ServiceCollection().BuildServiceProvider();

        var run = await Run(services);

        (run.Exit, run.Output).Should().Be((2, ""));
        run.Error.Should().Be(Lines("""
            Usage: pipelines run --pipeline <id> [--kind <capture|check|refresh|post_preview_capture|post_follow_up_capture>]
                   pipelines cancel --run <id>
                   pipelines pause|resume --pipeline <id>
                   pipelines active
                   pipelines hosts
                   pipelines unpause-host <host> [--lane <lane>]
                   pipelines pace --source <id|key> --ms <1000-60000>
                   pipelines schedule --pipeline <id> --kind <capture|check|refresh|post_preview_capture|post_follow_up_capture>
                       (--every <15s|15m|1h|2h30m|01:00:00> | --cron '<expr>' [--tz <zone>]) [--off|--on]
                       [--walk <full|new|resume>] [--batch <1-500>] [--gap-ms <0-60000|host>] [--parallel <1-16>]
                   pipelines schedule --pipeline <id> --kind <kind> --off|--on
                   pipelines auto-off --pipeline <id> --after <0-1000|default>
                   pipelines show --pipeline <id> [--runs <0-20>]
            """));
    }

    [Theory]
    [InlineData("run --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11")]
    [InlineData("cancel --run 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11")]
    [InlineData("pause --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11")]
    [InlineData("resume --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11")]
    [InlineData("active")]
    [InlineData("hosts")]
    [InlineData("unpause-host www.afisha.uz")]
    [InlineData("pace --source a --ms 1000")]
    [InlineData("schedule --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --kind capture --off")]
    [InlineData("auto-off --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11 --after 1")]
    [InlineData("show --pipeline 5b1f3a52-6f5e-4c3e-9c0f-0d6e4a1f7a11")]
    public async Task RunAsync_ShouldRefuseByName_WhenTheHostHasNoSourceServices(string commandLine)
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        string[] arguments = commandLine.Split(' ');

        var run = await Run(services, arguments);

        (run.Exit, run.Output).Should().Be((1, ""));
        run.Error.Should().Be(Lines($"pipelines {arguments[0]} runs on the internal source host; Scfd:Sources:Audience is public."));
    }

    [Fact]
    public async Task Cancel_ShouldRefuse_WhenTheRunFinishesBeforeTheCancel()
    {
        var runId = Guid.NewGuid();
        var run = new RunModel { Id = runId, PipelineId = Guid.NewGuid(), Type = WorkType.Capture, Status = RunStatus.Running, QueuedAtUtc = default };
        var runs = BrokerStub.Of<IRunBroker>(method => Task.FromResult(Result<RunModel>.Ok(method == "CancelAsync" ? run with { Status = RunStatus.Completed } : run)));
        await using var services = Stubbed(BrokerStub.Of<IRegistrationBroker>(method => throw new NotSupportedException(method)), runs);

        var cancel = await Run(services, "cancel", "--run", runId.ToString("D"));

        (cancel.Exit, cancel.Output).Should().Be((1, ""));
        cancel.Error.Should().Be(Lines($"pipelines cancel: Run {runId:D} finished as completed before the cancel."));
    }

    [Theory]
    [InlineData(RunStatus.Queued, true)]
    [InlineData(RunStatus.Completed, false)]
    public async Task Run_ShouldSayItWaitsForAWorker_OnlyWhenTheRunIsStillQueued(RunStatus status, bool isWaiting)
    {
        var run = new RunModel { Id = Guid.NewGuid(), PipelineId = Guid.NewGuid(), Type = WorkType.Capture, Status = status, QueuedAtUtc = default };
        var runs = BrokerStub.Of<IRunBroker>(method => method == "GetAllAsync"
            ? Task.FromResult(Result<IReadOnlyList<RunModel>>.Ok([])) : Task.FromResult(Result<RunModel>.Ok(run)));
        PipelinesRequest.TryParse(["run", "--pipeline", run.PipelineId.ToString("D")], out var request).Should().BeTrue();
        using var error = new StringWriter();

        await PipelineRunVerbService.QueueAsync(runs, request, isWorkerEnabled: false, error, CancellationToken.None);

        error.ToString().Contains(PipelinesVerb.WorkerOffWarning, StringComparison.Ordinal).Should().Be(isWaiting);
    }

    [Fact]
    public async Task Pace_ShouldNameEveryMatchInIdOrder_WhenTheNameMatchesSeveralSources()
    {
        static ContentSourceModel Source(string id)
        {
            return new()
            {
                Id = Guid.Parse(id), Key = "twice", Url = new Uri("https://twice.example/"), Name = "Twice", ContentPublisherId = default,
                PlatformInstanceType = default, ReadMethod = default, CapabilityPolicy = default!, RetentionClass = default!, RobotsPolicyType = default,
                Status = default, StateSinceUtc = default, CreatedAtUtc = default,
            };
        }

        IReadOnlyList<ContentSourceModel> sources = [Source("00000000-0000-0000-0000-000000000002"), Source("00000000-0000-0000-0000-000000000001")];
        var registry = BrokerStub.Of<IRegistrationBroker>(_ => Task.FromResult(Result<IReadOnlyList<ContentSourceModel>>.Ok(sources)));
        await using var services = Stubbed(registry, BrokerStub.Of<IRunBroker>(method => throw new NotSupportedException(method)));

        var pace = await Run(services, "pace", "--source", "TWICE", "--ms", "1000");

        (pace.Exit, pace.Output).Should().Be((1, ""));
        pace.Error.Should().Be(Lines("pipelines pace: 'TWICE' matches 2 sources (00000000-0000-0000-0000-000000000001, "
            + "00000000-0000-0000-0000-000000000002); name one by its id."));
    }

    [Fact]
    public async Task Schedule_ShouldSayTheRowIsSaved_WhenTheSavedPipelineHoldsNoRowOfTheKind()
    {
        var pipelineId = Guid.NewGuid();
        var saved = new PipelineModel
        {
            Id = pipelineId, ContentSourceId = Guid.NewGuid(), Name = "Gone row", ScopeKey = "s", Scope = new(), Status = PipelineStatus.Active,
            IsPinned = false, Limits = new(), Steps = new Dictionary<string, StepOverride>(), Schedules = [], CreatedAtUtc = default,
        };
        var registry = BrokerStub.Of<IRegistrationBroker>(_ => Task.FromResult(Result<PipelineModel>.Ok(saved)));
        await using var services = Stubbed(registry, BrokerStub.Of<IRunBroker>(method => throw new NotSupportedException(method)),
            BrokerStub.Of<IPipelineScheduleService>(_ => Task.FromResult(Result.Ok())));

        var schedule = await Run(services, "schedule", "--pipeline", pipelineId.ToString("D"), "--kind", "capture", "--every", "1h");

        schedule.Error.Should().Be(Lines($"capture of pipeline {pipelineId:D} is saved"));
        schedule.Output.Should().Be(Lines($$"""{"pipelineId":"{{pipelineId:D}}","schedules":[]}"""));
    }

    [Fact]
    public async Task Schedule_ShouldSpellEachCadenceInTheReportLine_WhenTheRowIsStoredInThatForm()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services, "--schedules");
        string id = pipelineId.ToString("D");

        var units = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "check", "--every", "1d1h1m1s");
        var fraction = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "check", "--every", "00:05:00.5000000");
        await SqlAsync(host.Services,
            "UPDATE scfd.schedules SET mode_type='adaptive',every_interval=interval '1 hour',max_interval=interval '6 hours',cron=NULL WHERE pipeline_id=@id AND type='check'",
            ("id", pipelineId));
        var adaptive = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "check", "--off");
        await SqlAsync(host.Services, "UPDATE scfd.schedules SET mode_type='manual',every_interval=NULL,max_interval=NULL WHERE pipeline_id=@id AND type='check'",
            ("id", pipelineId));
        var manual = await Run(host.Services, "schedule", "--pipeline", id, "--kind", "check", "--on");

        units.Error.Should().Be(Lines($"check of pipeline {id} runs every 25h1m1s"));
        fraction.Error.Should().Be(Lines($"check of pipeline {id} runs every 00:05:00.5000000"));
        adaptive.Error.Should().Be(Lines($"check of pipeline {id} runs every 1h to 6h, off"));
        manual.Error.Should().Be(Lines($"check of pipeline {id} runs only when queued"));
    }

    [Fact]
    public async Task Show_ShouldPrintTheNewestFiveRunsAndTheStoredTurnOff_WhenNoCountIsGiven()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        string id = pipelineId.ToString("D");
        for (var index = 0; index < 6; index++)
            (await Run(host.Services, "run", "--pipeline", id, "--kind", "refresh")).Exit.Should().Be(0);
        await SqlAsync(host.Services, """
            UPDATE scfd.pipelines SET auto_off_at='2001-05-06 07:08:09+00',auto_off_run_id=(SELECT id FROM scfd.runs WHERE pipeline_id=@id LIMIT 1),
                auto_off_failures=4,auto_off_reason='rate_limited',limits=limits::jsonb || '{"maxDuration":"PT1H30M"}' WHERE id=@id
            """, ("id", pipelineId));

        var show = await Run(host.Services, "show", "--pipeline", id);

        show.Exit.Should().Be(0, show.Error);
        show.Error.Should().BeEmpty();
        var line = LastLine(show.Output);
        line.GetProperty("runs").GetArrayLength().Should().Be(5);
        line.GetProperty("limits").GetProperty("maxDuration").GetString().Should().Be("1h30m");
        var off = line.GetProperty("autoOff").GetProperty("off");
        (off.GetProperty("atUtc").GetString(), off.GetProperty("failures").GetInt32(), off.GetProperty("reasonType").GetString())
            .Should().Be(("2001-05-06T07:08:09+00:00", 4, "rateLimited"));
    }

    [Fact]
    public async Task Hosts_ShouldPrintEachPauseLineAsWritten_WhenTheTimesAreFixed()
    {
        // The Thai calendar is 543 years ahead: a line that follows the machine's culture names another year.
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("th-TH");
        await using var host = await StartAsync();
        var empty = await Run(host.Services, "hosts");
        var pipelineId = await PipelineAsync(host.Services);
        await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));
        await SqlAsync(host.Services, """
            UPDATE scfd.host_lane SET paused_until='2099-01-02 03:04:05+00',consecutive_failures=3,last_challenge_type='WaitingRoom' WHERE host_key='www.afisha.uz';
            UPDATE scfd.host_state SET paused_until='2099-02-03 04:05:06+00',pause_reason='something else',retry_after_until='2099-03-04 05:06:07+00'
            WHERE host_key='www.afisha.uz'
            """);
        var everyLane = await Run(host.Services, "hosts");
        await SqlAsync(host.Services, """
            UPDATE scfd.host_lane SET consecutive_failures=1,last_challenge_type=NULL WHERE host_key='www.afisha.uz';
            UPDATE scfd.host_state SET pause_reason=NULL,retry_after_until=NULL WHERE host_key='www.afisha.uz'
            """);
        var unexplained = await Run(host.Services, "hosts");
        await SqlAsync(host.Services,
            "UPDATE scfd.host_state SET pause_reason='something else',retry_after_until='2099-03-04 05:06:07+00' WHERE host_key='www.afisha.uz'");
        await SqlAsync(host.Services, """
            INSERT INTO scfd.runs
            SELECT (jsonb_populate_record(r, jsonb_build_object('id', @processing::uuid, 'type', 'post_content_processing'))).*
            FROM scfd.runs r WHERE r.id=(SELECT run_id FROM scfd.work_item WHERE host_key='www.afisha.uz' AND state='queued' LIMIT 1);
            INSERT INTO scfd.host_lane(host_key,lane) VALUES('www.afisha.uz','process') ON CONFLICT DO NOTHING;
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,lane,target,due_at,not_before,created_at)
            SELECT gen_random_uuid(),@processing,pipeline_id,host_key,'process','process',target,now(),now(),now()
            FROM scfd.work_item WHERE host_key='www.afisha.uz' AND state='queued' LIMIT 1;
            UPDATE scfd.host_lane SET paused_until='2001-01-02 03:04:05+00' WHERE host_key='www.afisha.uz'
            """, ("processing", Guid.NewGuid()));
        var oneExempt = await Run(host.Services, "hosts");
        await SqlAsync(host.Services, """
            DELETE FROM scfd.work_item WHERE host_key='www.afisha.uz' AND lane<>'process';
            DELETE FROM scfd.host_lane WHERE host_key='www.afisha.uz' AND lane<>'process'
            """);
        var allExempt = await Run(host.Services, "hosts");

        empty.Error.Should().Be(Lines("0 host lane(s), 0 paused"));
        everyLane.Error.Should().Be(Lines(
            "www.afisha.uz/default paused until 2099-01-02T03:04Z after 3 failure(s) in a row, last challenge WaitingRoom",
            "www.afisha.uz paused until 2099-02-03T04:05Z by the host's pause (something else)",
            "www.afisha.uz paused until 2099-03-04T05:06Z by the host's Retry-After",
            "1 host lane(s), 1 paused"));
        unexplained.Error.Should().Be(Lines(
            "www.afisha.uz/default paused until 2099-01-02T03:04Z after 1 failure(s) in a row",
            "www.afisha.uz paused until 2099-02-03T04:05Z by the host's pause",
            "1 host lane(s), 1 paused"));
        oneExempt.Error.Should().Be(Lines(
            "www.afisha.uz paused until 2099-02-03T04:05Z by the host's pause (something else), every lane but process",
            "www.afisha.uz paused until 2099-03-04T05:06Z by the host's Retry-After, every lane but process",
            "2 host lane(s), 1 paused"));
        allExempt.Error.Should().Be(Lines("1 host lane(s), 0 paused"));
    }

    [Fact]
    public async Task UnpauseHost_ShouldNameEachClearedValueAndWhetherItWasOver_WhenTheTimesAreFixed()
    {
        await using var host = await StartAsync();
        var pipelineId = await PipelineAsync(host.Services);
        await Run(host.Services, "run", "--pipeline", pipelineId.ToString("D"));
        await SqlAsync(host.Services, """
            UPDATE scfd.host_lane SET paused_until='2001-01-02 03:04:05+00' WHERE host_key='www.afisha.uz';
            UPDATE scfd.host_state SET paused_until='2001-02-03 04:05:06+00',pause_reason='RateLimited',retry_after_until='2001-03-04 05:06:07+00'
            WHERE host_key='www.afisha.uz'
            """);
        var over = await Run(host.Services, "unpause-host", "www.afisha.uz");
        await SqlAsync(host.Services, "UPDATE scfd.host_lane SET consecutive_failures=2,last_challenge_type='CaptchaOther' WHERE host_key='www.afisha.uz'");
        var failures = await Run(host.Services, "unpause-host", "www.afisha.uz", "--lane", "default");
        await SqlAsync(host.Services, """
            UPDATE scfd.host_lane SET paused_until='2099-01-02 03:04:05+00' WHERE host_key='www.afisha.uz';
            UPDATE scfd.host_state SET paused_until='2099-02-03 04:05:06+00',retry_after_until='2099-03-04 05:06:07+00' WHERE host_key='www.afisha.uz'
            """);
        var ahead = await Run(host.Services, "unpause-host", "www.afisha.uz");

        over.Error.Should().Be(Lines(
            "www.afisha.uz/default: cleared the lane's pause until 2001-01-02T03:04Z (already over)",
            "www.afisha.uz: cleared the host's pause until 2001-02-03T04:05Z (already over)",
            "www.afisha.uz: cleared the host's Retry-After until 2001-03-04T05:06Z (already over)",
            "www.afisha.uz: cleared the host's pause reason (rateLimited)",
            "www.afisha.uz: nothing paused on every lane or the host; nothing to lift (cleared 4 stale value(s))"));
        failures.Error.Should().Be(Lines(
            "www.afisha.uz/default: cleared 2 failure(s) in a row (last challenge CaptchaOther, kept)",
            "www.afisha.uz: nothing paused on lane default or the host; nothing to lift (cleared 1 stale value(s))"));
        ahead.Error.Should().Be(Lines(
            "www.afisha.uz/default: cleared the lane's pause until 2099-01-02T03:04Z (last challenge CaptchaOther, kept)",
            "www.afisha.uz: cleared the host's pause until 2099-02-03T04:05Z",
            "www.afisha.uz: cleared the host's Retry-After until 2099-03-04T05:06Z",
            "www.afisha.uz: pause lifted on every lane and the host; the next claim may proceed"));
    }

    [Fact]
    public async Task Pipelines_ShouldAnswerItsUsageWithoutServing_WhenArgumentsAreMissing()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await ServiceHost.RunAsync(["pipelines", "show"],
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DB_CONNECTION"] = "Host=127.0.0.1;Port=1;Database=unreachable;Username=synthetic;Timeout=1",
                });
                builder.Configure();
                builder.Services.AddFakeFiles();
            },
            _ => throw new InvalidOperationException("A verb must not start the source host."),
            verbs => verbs.AddHostVerb(PipelinesVerb.Name, (services, verb, ct) =>
                PipelinesVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct)),
            output, error, CancellationToken.None);

        exit.Should().Be(2, error.ToString());
        error.ToString().Should().Contain("Usage: pipelines");
        output.ToString().Should().BeEmpty();
    }

    private static string Lines(params string[] lines)
    {
        return string.Concat(lines.Select(line => line + Environment.NewLine));
    }

    /// <summary>Gives the verb stubbed brokers; the two engine types it only looks up stay empty shells.</summary>
    private static ServiceProvider Stubbed(
        IRegistrationBroker registry,
        IRunBroker runs,
        IPipelineScheduleService? schedules = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(registry);
        services.AddSingleton(runs);
        services.AddSingleton((PipelineStages)RuntimeHelpers.GetUninitializedObject(typeof(PipelineStages)));
        services.AddSingleton((PipelineAutoOff)RuntimeHelpers.GetUninitializedObject(typeof(PipelineAutoOff)));
        if (schedules is not null)
            services.AddSingleton(schedules);

        return services.BuildServiceProvider();
    }

    private static JsonElement LastLine(string output)
    {
        using var document = JsonDocument.Parse(output.TrimEnd().Split('\n')[^1]);
        return document.RootElement.Clone();
    }

    /// <summary>Sets up the Ocharo Afisha channels and returns the pipeline of the first.</summary>
    private static async Task<Guid> PipelineAsync(IServiceProvider services, params string[] extra)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await OcharoSetupVerb.RunAsync(services, ["setup", "--publisher", "afisha", .. extra], output, error, CancellationToken.None);

        exit.Should().Be(0, error.ToString());
        return LastLine(output.ToString()).GetProperty("subscriptions")[0].GetProperty("pipelineId").GetGuid();
    }

    /// <summary>Names the pipeline, sets a page limit and adds a disabled Post FollowUp Capture stage.</summary>
    private static async Task TuneAsync(IServiceProvider services, Guid pipelineId)
    {
        using var scope = services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var original = (await registry.GetPipelineAsync(pipelineId)).ValueOrThrow();
        (await registry.UpdatePipelineAsync(pipelineId, new()
        {
            Name = "Afisha for the verb test",
            Scope = original.Scope,
            Schedules =
            [
                .. original.Schedules.Select(schedule => new ScheduleDeclaration
                {
                    Type = schedule.Type, ModeType = schedule.ModeType, Every = schedule.Every, MaxEvery = schedule.MaxEvery, Cron = schedule.Cron,
                    TimeZone = schedule.TimeZone, Window = schedule.Window, IsEnabled = schedule.IsEnabled,
                    Stage = schedule.Stage,
                }),
                new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(30), IsEnabled = false, Stage = new() { BatchSize = 17 } },
            ],
            Limits = new() { MaxPages = 7 },
        })).ValueOrThrow();
    }

    private static async Task<PipelineModel> ReadAsync(IServiceProvider services, Guid pipelineId)
    {
        using var scope = services.CreateScope();

        return (await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().GetPipelineAsync(pipelineId)).ValueOrThrow();
    }

    private static async Task<IReadOnlyList<RunModel>> RunsAsync(IServiceProvider services, Guid pipelineId)
    {
        using var scope = services.CreateScope();

        return (await scope.ServiceProvider.GetRequiredService<IRunBroker>().GetAllAsync([pipelineId], RunListConstants.DefaultLimit)).ValueOrThrow();
    }

    private static async Task SetStatusAsync(
        IServiceProvider services,
        string runId,
        string status)
    {
        await using var connection = new NpgsqlConnection(services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"]);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("UPDATE scfd.runs SET status=@status WHERE id=@id", connection);
        command.Parameters.AddWithValue("status", status);
        command.Parameters.AddWithValue("id", Guid.Parse(runId));
        (await command.ExecuteNonQueryAsync()).Should().Be(1);
    }

    private static async Task<int> SqlAsync(
        IServiceProvider services,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"]);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);

        return await command.ExecuteNonQueryAsync();
    }

    private static async Task<T?> ScalarAsync<T>(
        IServiceProvider services,
        string sql,
        params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"]);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        var scalar = await command.ExecuteScalarAsync();

        return scalar is null or DBNull ? default : (T)scalar;
    }

    private static async Task<int> PaceAsync(IServiceProvider services, ContentSourceModel source)
    {
        using var scope = services.CreateScope();
        var overview = (await scope.ServiceProvider.GetRequiredService<IContentSourceOverviewBroker>().GetAllOverviewsAsync()).ValueOrThrow();

        return overview.Single(item => item.ContentSourceId == source.Id).Health.MinDelayMs;
    }

    private static async Task<List<ContentSourceModel>> OcharoContentSourcesAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var tenant = (await registry.GetAllTenantsAsync()).ValueOrThrow().Single(item => item.Slug == "ocharo");
        var sources = new List<ContentSourceModel>();
                    sources.AddRange((await registry.GetAllContentSourcesAsync()).ValueOrThrow());

        return sources;
    }

    private static async Task Ocharo(IServiceProvider services, params string[] arguments)
    {
        var run = await VerbOutput.CaptureAsync((output, error) => OcharoSetupVerb.RunAsync(services, arguments, output, error, CancellationToken.None));

        run.Exit.Should().Be(0, run.Error);
    }

    /// <summary>Builds and configures the source host without starting it, so no worker runs.</summary>
    private static async Task<WebApplication> StartAsync(bool isWorkerEnabled = false)
    {
        var database = await ContentSourcePostgres.NewDatabaseAsync();
        var builder = TestHostBuilder.Compose(new()
        {
            ["DatabaseSettings:ConnectionString"] = database,
            ["Scfd:Worker:Enabled"] = isWorkerEnabled ? "true" : "false",
        });
        var host = builder.BuildOwning(database);
        await host.ConfigureAsync();

        return host;
    }

    private static Task<(int Exit, string Output, string Error)> Run(IServiceProvider services, params string[] arguments)
    {
        return VerbOutput.CaptureAsync((output, error) => PipelinesVerb.RunAsync(services, arguments, output, error, CancellationToken.None));
    }
}
