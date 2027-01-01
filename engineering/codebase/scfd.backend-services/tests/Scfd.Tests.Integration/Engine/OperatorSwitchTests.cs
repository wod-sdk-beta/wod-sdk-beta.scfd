using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace Scfd.Tests.Integration.Engine;

/// <summary>A row an operator turned off stays off through setups and seeds, whatever it was before.</summary>
public sealed class OperatorSwitchTests
{
    [Theory]
    [InlineData(WorkType.Capture, "on")]
    [InlineData(WorkType.Capture, "off")]
    [InlineData(WorkType.Capture, "missing")]
    [InlineData(WorkType.PostPreviewCapture, "on")]
    [InlineData(WorkType.PostPreviewCapture, "off")]
    [InlineData(WorkType.PostPreviewCapture, "missing")]
    public async Task Off_ShouldMarkTheRowAndKeepTheFirstTime_WhateverTheRowWasBefore(WorkType type, string before)
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: before == "missing" ? [] : [Hourly(type) with { IsEnabled = before == "on" }]);
        var declared = await RowAsync(host, registration.PipelineId, type);
        (declared is null).Should().Be(before == "missing");
        (declared?.TurnedOffAtUtc).Should().BeNull("a declared row is nobody's switch");
        var first = host.Clock.GetUtcNow();

        await SaveAsync(host, registration.PipelineId, Hourly(type) with { IsEnabled = false });

        var off = await RowAsync(host, registration.PipelineId, type);
        (off!.IsEnabled, off.TurnedOffAtUtc).Should().Be((false, first));

        host.Clock.Advance(TimeSpan.FromHours(1));
        await SaveAsync(host, registration.PipelineId, Hourly(type) with { IsEnabled = false });
        await TurnOnAsync(host, registration.PipelineId, Hourly(type));

        (await RowAsync(host, registration.PipelineId, type)).Should().Be(off, "neither a second \"off\" nor a setup writes the row");

        await SaveAsync(host, registration.PipelineId, Hourly(type));

        var on = await RowAsync(host, registration.PipelineId, type);
        (on!.IsEnabled, on.TurnedOffAtUtc).Should().Be((true, null));
    }

    [Fact]
    public async Task ChangeAsync_ShouldWriteOnlyTheNamedRow()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [Hourly(WorkType.Capture), Hourly(WorkType.Check), Hourly(WorkType.PostFollowUpCapture) with { IsEnabled = false }]);
        var others = await OtherRowsAsync(host);
        var window = new ScheduleWindow { Start = new(8, 0), End = new(20, 0) };
        await host.ExecuteAsync("UPDATE scfd.schedules SET window_start=@start,window_end=@end WHERE type='capture'", ("start", window.Start), ("end", window.End));

        await ChangeAsync(host, registration.PipelineId, WorkType.Capture, row => row with { Every = TimeSpan.FromHours(3) });

        var capture = await RowAsync(host, registration.PipelineId, WorkType.Capture);
        (capture!.Every, capture.Window, capture.IsEnabled).Should().Be((TimeSpan.FromHours(3), window, true));
        (await OtherRowsAsync(host)).Should().Be(others, "the pipeline and its other schedules are not written");
    }

    [Fact]
    public async Task ChangeAsync_ShouldRefuseWhatThePipelineCannotHold_AndWriteNothing()
    {
        await using var host = await EngineHost.StartAsync();
        var registration = await host.RegisterAsync(schedules: [Hourly(WorkType.PostPreviewCapture), Hourly(WorkType.Capture) with { IsEnabled = false }]);
        var rows = await PipelinePlanSnapshot.RowsAsync(host.ConnectionString);

        (await RefusedAsync(registration.PipelineId, WorkType.Capture, row => row with { IsEnabled = true })).Message
            .Should().Be("A section runs either capture or the Post Preview Capture and Post FollowUp Capture stages.");
        (await RefusedAsync(registration.PipelineId, WorkType.Refresh, row => row)).Type.Should().Be(AppErrorType.Validation, "a new row needs a cadence");
        (await RefusedAsync(Guid.NewGuid(), WorkType.Capture, row => row)).Type.Should().Be(AppErrorType.NotFound);

        (await PipelinePlanSnapshot.RowsAsync(host.ConnectionString)).Should().Be(rows);

        async Task<AppError> RefusedAsync(
            Guid pipelineId,
            WorkType type,
            Func<ScheduleDeclaration, ScheduleDeclaration> change)
        {
            using var scope = host.Services.CreateScope();

            return (await scope.ServiceProvider.GetRequiredService<IPipelineScheduleService>().ChangeAsync(pipelineId, type, change))
                .Should().BeOfType<Result.Failure>().Subject.Error;
        }
    }

    [Theory]
    [InlineData(WorkType.PostPreviewCapture, true)]
    [InlineData(WorkType.PostPreviewCapture, false)]
    [InlineData(WorkType.PostContentProcessing, true)]
    public async Task StageSeed_ShouldLeaveTheRowAsItIs_WhenAnOperatorTurnedItOff(WorkType type, bool isSeedOn)
    {
        await using var host = await EngineHost.StartAsync();
        // A row saved with no stage options, as a pipeline update may, is one a seed fills in.
        var plain = Hourly(type) with { Stage = null };
        var registration = await host.RegisterAsync(schedules: [plain]);
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var pipeline = (await registry.GetPipelineAsync(registration.PipelineId)).ValueOrThrow();
        (await registry.UpdatePipelineAsync(pipeline.Id, new() { Scope = pipeline.Scope, Schedules = [plain with { IsEnabled = false }] })).ValueOrThrow();
        var off = await PipelinePlanSnapshot.RowsAsync(host.ConnectionString);

        (await SeedAsync()).Should().BeFalse();

        (await PipelinePlanSnapshot.RowsAsync(host.ConnectionString)).Should().Be(off);

        // The same row that nobody turned off takes the seed.
        await host.ExecuteAsync("UPDATE scfd.schedules SET turned_off_at=NULL");
        (await SeedAsync()).Should().BeTrue();
        var seeded = await RowAsync(host, pipeline.Id, type);
        (seeded!.IsEnabled, seeded.TurnedOffAtUtc, seeded.Stage!.BatchSize).Should().Be((isSeedOn, null, 5), "a seed is no operator's switch");

        async Task<bool> SeedAsync()
        {
            var stored = (await registry.GetPipelineAsync(pipeline.Id)).ValueOrThrow();
            var source = (await registry.GetContentSourceAsync(stored.ContentSourceId)).ValueOrThrow();

            return (await scope.ServiceProvider.GetRequiredService<PipelineStages>().SaveAsync(stored, source, Hourly(type) with { IsEnabled = isSeedOn },
                seedOnly: true, CancellationToken.None)).ValueOrThrow();
        }
    }

    private static ScheduleDeclaration Hourly(WorkType type)
    {
        return new()
        {
            Type = type, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1),
            Stage = type is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture or WorkType.PostContentProcessing ? new() { BatchSize = 5 } : null,
        };
    }

    /// <summary>Saves one row as its operator does: a stage through the stage save, any other kind as the verb.</summary>
    private static async Task SaveAsync(
        EngineHost host,
        Guid pipelineId,
        ScheduleDeclaration row)
    {
        if (row.Stage is null)
        {
            await ChangeAsync(host, pipelineId, row.Type, _ => row);
            return;
        }

        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var pipeline = (await registry.GetPipelineAsync(pipelineId)).ValueOrThrow();
        var source = (await registry.GetContentSourceAsync(pipeline.ContentSourceId)).ValueOrThrow();
        (await scope.ServiceProvider.GetRequiredService<PipelineStages>().SaveAsync(pipeline, source, row, seedOnly: false, CancellationToken.None)).ValueOrThrow();
    }

    private static async Task ChangeAsync(
        EngineHost host,
        Guid pipelineId,
        WorkType type,
        Func<ScheduleDeclaration, ScheduleDeclaration> change)
    {
        using var scope = host.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<IPipelineScheduleService>().ChangeAsync(pipelineId, type, change)).Should().BeOfType<Result.Success>();
    }

    private static async Task TurnOnAsync(
        EngineHost host,
        Guid pipelineId,
        ScheduleDeclaration row)
    {
        using var scope = host.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<IPipelineScheduleService>().TurnOnAsync(pipelineId, [row])).Should().BeOfType<Result.Success>();
    }

    private static async Task<ScheduleModel?> RowAsync(
        EngineHost host,
        Guid pipelineId,
        WorkType type)
    {
        using var scope = host.Services.CreateScope();

        return (await scope.ServiceProvider.GetRequiredService<IRegistrationBroker>().GetPipelineAsync(pipelineId)).ValueOrThrow()
            .Schedules.SingleOrDefault(row => row.Type == type);
    }

    private static Task<string> OtherRowsAsync(EngineHost host)
    {
        return host.ScalarAsync<string>("""
            SELECT string_agg(line, E'\n' ORDER BY line) FROM (
                SELECT p.xmin::text || row_to_json(p)::text AS line FROM scfd.pipelines p
                UNION ALL SELECT s.xmin::text || row_to_json(s)::text FROM scfd.schedules s WHERE s.type <> 'capture') AS stored
            """);
    }
}
