using System.Text.Json;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using Scfd.Api.Pipelines;
using Scfd.Api.Sources;
using Scfd.Api.Subscriptions.Formatters;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace Scfd.Api.Ocharo;

/// <summary>Answers <c>ocharo setup|status</c>: the idempotent Ocharo setup, run on the host's services.</summary>
/// <remarks>Described in <c>engineering/deployment/deployment.md</c> § Provisioning Ocharo on a target.</remarks>
public static class OcharoSetupVerb
{
    /// <summary>Holds the verb's name, the first process argument.</summary>
    public const string Name = "ocharo";

    private const string Usage = "Usage: ocharo setup [--publisher <id>]... [--tenant <slug>] [--instagram] [--schedules] [--selector [--selector-reset]] [--run] [--refresh]\n"
        + "       ocharo setup --publisher <id> [--publisher <id>]... --instagram-hourly|--instagram-manual [--selector] [--run]\n"
        + "       ocharo status [--publisher <id>]... [--tenant <slug>]";

    /// <summary>Runs the verb over the host's services.</summary>
    /// <param name="services">The built host's services.</param>
    /// <param name="arguments">The arguments after the verb's name.</param>
    /// <param name="output">Standard output: the result line only.</param>
    /// <param name="error">Standard error: the report.</param>
    /// <param name="ct">The token that cancels the verb.</param>
    /// <returns>The exit code.</returns>
    public static async Task<int> RunAsync(
        IServiceProvider services,
        IReadOnlyList<string> arguments,
        TextWriter output,
        TextWriter error,
        CancellationToken ct)
    {
        if (arguments is ["status", ..])
            return await StatusAsync(services, arguments, output, error, ct);
        if (!TryParse(arguments, out var publishers, out var tenant, out var schedules, out var includeInstagram, out var kinds,
                out var selector, out var selectorReset, out var instagramHourly))
        {
            await error.WriteLineAsync(Usage);

            return 2;
        }
        if (includeInstagram && kinds.Contains(WorkType.Refresh))
        {
            await error.WriteLineAsync("ocharo setup: --instagram cannot be combined with --refresh. Use --run for a bounded recent-media capture.");

            return 2;
        }

        await using var scope = services.CreateAsyncScope();

        if (scope.ServiceProvider.GetService<OcharoContentSourceProvisioner>() is not { } provisioner)
        {
            await error.WriteLineAsync("ocharo setup runs on the internal source host; Scfd:Sources:Audience is public.");

            return 1;
        }
        if (!await services.TryCheckStoreLevelAsync(Name, error, ct))
            return 1;

        // A setup reads the synced publishers and sources, so it runs the serving startup's sync first; a status reads only.
        if (!await services.TrySyncContentPackagesAsync("ocharo setup", "nothing was provisioned", error, ct))
            return 1;

        var setup = await provisioner.EnsureAsync(schedules, ct, includeInstagram, publishers.Count == 0 ? null : publishers, tenant, selector: selector,
            selectorReset: selectorReset, instagramHourly: instagramHourly);

        if (setup is not Result<OcharoSetup>.Success { Value: var value })
        {
            await error.WriteLineAsync("ocharo setup refused: " + ((Result<OcharoSetup>.Failure)setup).Error.Message);

            return 1;
        }

        var runs = new List<object>();
        bool isEveryRunQueued = true;

        // Setup has written by now, so the report prints however the queueing ends.
        try
        {
            if (kinds.Count > 0)
            {
                var broker = scope.ServiceProvider.GetRequiredService<IRunBroker>();
                foreach (var (source, kind) in value.ContentSources.SelectMany(source => kinds.Select(kind => (source, kind))))
                {
                    var started = await broker.StartAsync(source.PipelineId, kind, ct);

                    if (started is Result<RunModel>.Success { Value: { Status: not RunStatus.Failed } queued })
                    {
                        runs.Add(new { pipelineId = source.PipelineId, type = kind == WorkType.Refresh ? "refresh" : "capture", runId = queued.Id });
                        continue;
                    }

                    isEveryRunQueued = false;
                    await error.WriteLineAsync($"ocharo setup could not queue a {kind} run for {source.ContentPublisherId}/{source.ChannelId}: "
                        + (started is Result<RunModel>.Success { Value: var failed } ? failed.Message
                            : ((Result<RunModel>.Failure)started).Error.Message));

                    // A refusal stops the queueing; a run stored as failed is one pipeline's own.
                    if (started is Result<RunModel>.Failure)
                        break;
                }
            }
        }
        finally
        {
            await ReportAsync(scope.ServiceProvider, value, runs, output, error);
        }

        return isEveryRunQueued ? 0 : 1;
    }

    /// <summary>Prints what setup made and queued.</summary>
    private static async Task ReportAsync(
        IServiceProvider services,
        OcharoSetup value,
        IReadOnlyList<object> runs,
        TextWriter output,
        TextWriter error)
    {
        foreach (var source in value.ContentSources)
            await error.WriteLineAsync($"{source.ContentPublisherId}/{source.ChannelId}: pipeline {source.PipelineId}, subscription {source.SubscriptionId}"
                + SetupLookup.LeftAlone(source.SubscriptionStatus, source.SchedulesLeftOff));
        if (value is { SelectorSubscriptionId: { } selectorId, SelectorStatus: { } state })
            await error.WriteLineAsync($"selector {OcharoSelector.Current.Name}: subscription {selectorId}, version {value.SelectorVersion}"
                + SetupLookup.LeftAlone(state, []));
        foreach (var entry in value.Skipped)
            await error.WriteLineAsync($"skipped {entry}: the instance turned it off; name it with --publisher to turn it on again");
        await error.WriteLineAsync($"tenant {value.TenantId}, {value.ContentSources.Count} subscription(s), {runs.Count} run(s) queued");
        bool isWorkerEnabled = PipelinesVerb.IsWorkerEnabled(services);
        if (runs.Count > 0 && !isWorkerEnabled)
            await error.WriteLineAsync(PipelinesVerb.WorkerOffWarning);
        var result = new OrderedDictionary<string, object?>
        {
            ["tenantId"] = value.TenantId,
            ["subscriptions"] = value.ContentSources.Select(source => new
            {
                contentPublisherId = source.ContentPublisherId,
                channelId = source.ChannelId,
                pipelineId = source.PipelineId,
                subscriptionId = source.SubscriptionId,
                subscriptionStatus = Snake(source.SubscriptionStatus),
                schedulesLeftOff = source.SchedulesLeftOff.Select(Snake),
            }).ToArray(),
        };
        if (value.SelectorStatus is { } selectorStatus)
        {
            result["selectorSubscriptionId"] = value.SelectorSubscriptionId;
            result["selectorVersion"] = value.SelectorVersion;
            result["selectorStatus"] = Snake(selectorStatus);
        }
        result["runs"] = runs;
        result["isWorkerEnabled"] = isWorkerEnabled;
        result["skipped"] = value.Skipped;
        await output.WriteLineAsync(JsonSerializer.Serialize(result));
    }

    private static async Task<int> StatusAsync(
        IServiceProvider services,
        IReadOnlyList<string> arguments,
        TextWriter output,
        TextWriter error,
        CancellationToken ct)
    {
        var publishers = new List<string>();
        string tenant = OcharoContentSourceProvisioner.DefaultTenantSlug;
        for (var index = 1; index < arguments.Count; index++)
        {
            bool valued = index + 1 < arguments.Count && !arguments[index + 1].StartsWith("--", StringComparison.Ordinal);
            switch (arguments[index])
            {
                case "--publisher" when valued:
                    publishers.Add(arguments[++index]);
                    break;
                case "--tenant" when valued:
                    tenant = arguments[++index];
                    break;
                default:
                    await error.WriteLineAsync(Usage);

                    return 2;
            }
        }

        await using var scope = services.CreateAsyncScope();

        if (scope.ServiceProvider.GetService<OcharoContentSourceProvisioner>() is not { } provisioner)
        {
            await error.WriteLineAsync("ocharo status runs on the internal source host; Scfd:Sources:Audience is public.");

            return 1;
        }
        if (!await services.TryCheckStoreLevelAsync(Name, error, ct))
            return 1;

        var read = await provisioner.ReadAsync(publishers.Count == 0 ? null : publishers, tenant, ct);

        if (read is not Result<OcharoStatus>.Success { Value: var status })
        {
            await error.WriteLineAsync("ocharo status: " + ((Result<OcharoStatus>.Failure)read).Error.Message);

            return 1;
        }

        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var lines = new List<string>();
        foreach (var channel in status.Channels)
        {
            string name = channel.ContentPublisherId + "/" + channel.ChannelId;

            if (channel.Pipeline is not { } pipeline)
            {
                lines.Add(name + " none");
                continue;
            }

            IReadOnlyList<RunModel> recent = await runs.GetAllAsync([pipeline.Id], 20, ct) is Result<IReadOnlyList<RunModel>>.Success { Value: var list }
                ? list : [];
            var parts = pipeline.Schedules.OrderBy(schedule => schedule.Type).Select(schedule =>
            {
                string cadence = schedule.IsEnabled ? Cadence(schedule) + " due " + Time(schedule.NextDueAtUtc) : "off";
                RunModel? last = recent.Where(run => run.Type == schedule.Type).MaxBy(run => run.QueuedAtUtc);
                return $"{Snake(schedule.Type)} {cadence}" + (last is null ? "" : $" last {Snake(last.Status)}"
                    + (last.CompletionReasonType is { } reason ? "/" + Snake(reason) : "") + " " + Time(last.FinishedAtUtc ?? last.QueuedAtUtc));
            });
            string schedules = string.Join("; ", parts);
            string line = name + " " + (schedules.Length == 0 ? "no schedules" : schedules);
            lines.Add(line);
            await error.WriteLineAsync($"{line} (pipeline {pipeline.Id})");
        }
        var subscriptions = status.Subscriptions.Select(subscription => $"{Label(subscription, status.Channels)} {SubscriptionTextFormatter.Lag(subscription)}").ToList();
        foreach (string line in subscriptions)
            await error.WriteLineAsync("subscription " + line);
        await output.WriteLineAsync(JsonSerializer.Serialize(new { tenant, pipelines = lines, subscriptions }));

        return 0;
    }

    /// <summary>Names a channel subscription by its registry channel, and any other as every verb does.</summary>
    private static string Label(SubscriptionModel subscription, IReadOnlyList<OcharoChannelStatus> channels)
    {
        return channels.FirstOrDefault(channel => subscription.PipelineId is { } followed && channel.Pipeline?.Id == followed) is { } channel
            ? channel.ContentPublisherId + "/" + channel.ChannelId : SubscriptionTextFormatter.Label(subscription);
    }

    private static string Cadence(ScheduleModel schedule)
    {
        return schedule switch
        {
            { Cron: { Length: > 0 } } => "cron",
            { Every: { } every } when every.TotalDays >= 1 && every.TotalDays % 1 == 0 => $"{every.TotalDays:0}d",
            { Every: { } every } when every.TotalHours >= 1 && every.TotalHours % 1 == 0 => $"{every.TotalHours:0}h",
            { Every: { } every } => $"{every.TotalMinutes:0}m",
            _ => "on",
        };
    }

    private static string Time(DateTimeOffset? at)
    {
        return at?.UtcDateTime.ToString("MM-dd'T'HH:mm'Z'", System.Globalization.CultureInfo.InvariantCulture) ?? "-";
    }

    private static string Snake<TEnum>(TEnum value) where TEnum : struct, Enum
    {
        return CaseMapper.ToSnakeCase(value.ToString());
    }

    private static bool TryParse(
        IReadOnlyList<string> arguments,
        out List<string> publishers,
        out string tenant,
        out bool schedules,
        out bool includeInstagram,
        out List<WorkType> kinds,
        out bool selector,
        out bool selectorReset,
        out bool? instagramHourly)
    {
        publishers = [];
        tenant = OcharoContentSourceProvisioner.DefaultTenantSlug;
        schedules = false;
        includeInstagram = false;
        kinds = [];
        selector = false;
        selectorReset = false;
        instagramHourly = null;

        if (arguments is not ["setup", ..])
            return false;

        for (var index = 1; index < arguments.Count; index++)
        {
            switch (arguments[index])
            {
                case "--publisher" when index + 1 < arguments.Count && !arguments[index + 1].StartsWith("--", StringComparison.Ordinal):
                    publishers.Add(arguments[++index]);
                    break;
                case "--tenant" when index + 1 < arguments.Count && !arguments[index + 1].StartsWith("--", StringComparison.Ordinal):
                    tenant = arguments[++index];
                    break;
                case "--schedules":
                    schedules = true;
                    break;
                case "--instagram":
                    includeInstagram = true;
                    break;
                case "--instagram-hourly" or "--instagram-manual" when instagramHourly is null:
                    includeInstagram = true;
                    instagramHourly = arguments[index] == "--instagram-hourly";
                    break;
                case "--selector":
                    selector = true;
                    break;
                case "--selector-reset":
                    selectorReset = true;
                    break;
                case "--run" when !kinds.Contains(WorkType.Capture):
                    kinds.Add(WorkType.Capture);
                    break;
                case "--refresh" when !kinds.Contains(WorkType.Refresh):
                    kinds.Add(WorkType.Refresh);
                    break;
                case "--run" or "--refresh":
                    break;
                default:
                    return false;
            }
        }

        return !selectorReset || selector;
    }
}
