using System.Text.Json;
using Microsoft.Extensions.Options;
using Scfd.Api.Configurations;
using Scfd.Api.Pipelines.Models;
using Scfd.Api.Pipelines.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace Scfd.Api.Pipelines;

/// <summary>Answers <c>pipelines</c>: controls runs, schedules and pace; reads pipeline and host state.</summary>
/// <remarks>Described in <c>scfd.backend-services/service/Scfd.Api/Pipelines/pipelines.md</c>.</remarks>
public static class PipelinesVerb
{
    /// <summary>Holds the verb's name, the first process argument.</summary>
    public const string Name = "pipelines";

    /// <summary>Holds the stderr line a verb writes after it queues a run on a target with no engine worker.</summary>
    public const string WorkerOffWarning = "Scfd:Worker:Enabled is false on this target; the run waits for a worker.";

    private const string Usage = """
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
        """;

    /// <summary>Reads whether the host's engine worker runs queued work (<c>Scfd:Worker:Enabled</c>).</summary>
    /// <param name="services">The host's services.</param>
    /// <returns>Whether a queued run will be claimed on this target.</returns>
    public static bool IsWorkerEnabled(IServiceProvider services)
    {
        return services.GetService<IOptions<ScfdEngineOptions>>()?.Value.Enabled ?? true;
    }

    /// <summary>Runs the verb over the host's services.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="arguments">The arguments after the verb's name.</param>
    /// <param name="output">Standard output: the last line is the result as one JSON object.</param>
    /// <param name="error">Standard error: usage, refusals and a one-line report.</param>
    /// <param name="ct">The token that cancels the verb.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(
        IServiceProvider services,
        IReadOnlyList<string> arguments,
        TextWriter output,
        TextWriter error,
        CancellationToken ct)
    {
        if (!PipelinesRequest.TryParse(arguments, out var request))
        {
            await error.WriteLineAsync(Usage);

            return 2;
        }

        await using var scope = services.CreateAsyncScope();

        if (scope.ServiceProvider.GetService<IRegistrationBroker>() is not { } registry
            || scope.ServiceProvider.GetService<IRunBroker>() is not { } runs
            || scope.ServiceProvider.GetService<PipelineStages>() is not { } stages
            || scope.ServiceProvider.GetService<PipelineAutoOff>() is not { } autoOff)
        {
            await error.WriteLineAsync($"pipelines {request.Command} runs on the internal source host; Scfd:Sources:Audience is public.");

            return 1;
        }
        if (!await services.TryCheckStoreLevelAsync(Name, error, ct))
            return 1;

        // A run starts in a fresh process whose eligible sources are empty until the serving startup's sync fills them.
        if (request.Command == "run" && !await services.TrySyncContentPackagesAsync("pipelines run", "no run was started", error, ct))
            return 1;

        try
        {
            object result = request.Command switch
            {
                "run" => await PipelineRunVerbService.QueueAsync(runs, request, IsWorkerEnabled(scope.ServiceProvider), error, ct),
                "cancel" => await PipelineRunVerbService.CancelAsync(runs, request, error, ct),
                "pause" or "resume" => await PipelineRunVerbService.PauseAsync(runs, request, error, ct),
                "active" => await PipelineRunVerbService.ActiveAsync(scope.ServiceProvider, error, ct),
                "hosts" => await PipelineHostVerbService.HostsAsync(runs, scope.ServiceProvider, error, ct),
                "unpause-host" => await PipelineHostVerbService.UnpauseHostAsync(scope.ServiceProvider.GetRequiredService<ScfdEngine>(), request, error, ct),
                "pace" => await PipelineHostVerbService.PaceAsync(registry, runs, request, error, ct),
                "schedule" => await PipelineScheduleVerbService.ScheduleAsync(registry, stages,
                    scope.ServiceProvider.GetRequiredService<IPipelineScheduleService>(), request, error, ct),
                "auto-off" => await PipelineScheduleVerbService.AutoOffAsync(autoOff, request, error, ct),
                _ => await PipelineReportVerbService.ShowAsync(registry, runs, autoOff, scope.ServiceProvider, request, ct),
            };
            await output.WriteLineAsync(JsonSerializer.Serialize(result));

            return 0;
        }
        catch (VerbRefusal refusal)
        {
            await error.WriteLineAsync($"pipelines {request.Command}: {refusal.Message}");

            return 1;
        }
    }
}
