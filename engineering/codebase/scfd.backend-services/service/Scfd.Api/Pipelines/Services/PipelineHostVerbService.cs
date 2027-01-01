using System.Globalization;
using Npgsql;
using Scfd.Api.Configurations;
using Scfd.Api.Pipelines.Models;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Api.Pipelines.Services;

/// <summary>Answers the <c>pipelines</c> commands on hosts: hosts, unpause-host and pace.</summary>
internal static class PipelineHostVerbService
{
    /// <summary>Lists each host lane with its pause and its host's pause and Retry-After.</summary>
    internal static async Task<object> HostsAsync(
        IRunBroker runs,
        IServiceProvider services,
        TextWriter error,
        CancellationToken ct)
    {
        var now = services.GetRequiredService<IUtcClock>().UtcNow;
        var lanes = new Dictionary<(string Host, string Lane), HostHealthModel>();
        foreach (var lane in (await runs.HostsAsync(ct)).ValueOrRefuse())
            lanes[(lane.HostKey, lane.Lane)] = lane;

        var states = new Dictionary<string, HostStateModel>(StringComparer.Ordinal);
        var heldByHost = new Dictionary<(string Host, string Lane), bool>();
        var lanePauses = new Dictionary<(string Host, string Lane), DateTimeOffset>();
        if (lanes.Count > 0)
        {
            var dataSource = services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
            string[] hostKeys = [.. lanes.Keys.Select(key => key.Host).Distinct(StringComparer.Ordinal)];
            (states, lanePauses, heldByHost) = await PostgresPipelineReportRepository.ReadHostsAsync(dataSource, hostKeys, now, ct);
        }

        var hosts = lanes.Values.OrderBy(lane => lane.HostKey, StringComparer.Ordinal).ThenBy(lane => lane.Lane, StringComparer.Ordinal)
            .Select(lane =>
            {
                var state = states.GetValueOrDefault(lane.HostKey);
                // The lane's own pause, past or not: the list's PausedUntilUtc is the pause in force, the host's too.
                DateTimeOffset? laneUntil = lanePauses.TryGetValue((lane.HostKey, lane.Lane), out var own) ? own : null;

                return new
                {
                    host = lane.HostKey,
                    lane = lane.Lane,
                    isPaused = laneUntil > now
                        || (IsHeld(lane.HostKey, lane.Lane) && (state?.PausedUntil > now || state?.RetryAfterUntil > now)),
                    pausedUntilUtc = laneUntil,
                    consecutiveFailures = lane.ConsecutiveFailures,
                    lastChallengeType = lane.LastChallengeType?.ToString(),
                    hostPausedUntilUtc = state?.PausedUntil,
                    retryAfterUntilUtc = state?.RetryAfterUntil,
                    pauseReasonType = state?.ReasonType is { } stored ? HostPauseReason(stored) : null,
                    queued = lane.Queued,
                    running = lane.Running,
                };
            }).ToArray();
        foreach (var lane in hosts)
            if (lane.pausedUntilUtc is { } until && until > now)
                await error.WriteLineAsync($"{lane.host}/{lane.lane} paused until {Utc(until)} after "
                    + $"{lane.consecutiveFailures} failure(s) in a row" + (lane.lastChallengeType is { Length: > 0 } challenge ? $", last challenge {challenge}" : ""));
        foreach (var group in hosts.GroupBy(lane => lane.host))
        {
            // A lane whose work is all Post Content Processing is exempt from the host's pause and Retry-After.
            string[] exempt = [.. group.Where(lane => !IsHeld(lane.host, lane.lane)).Select(lane => lane.lane)];
            if (exempt.Length == group.Count())
                continue;

            var host = group.First();
            string held = exempt.Length > 0 ? $", every lane but {string.Join(", ", exempt)}" : "";
            if (host.hostPausedUntilUtc is { } until && until > now)
                await error.WriteLineAsync($"{host.host} paused until {Utc(until)} by the host's pause"
                    + (host.pauseReasonType is { Length: > 0 } reason ? $" ({reason})" : "") + held);
            if (host.retryAfterUntilUtc is { } retry && retry > now)
                await error.WriteLineAsync($"{host.host} paused until {Utc(retry)} by the host's Retry-After{held}");
        }
        await error.WriteLineAsync($"{hosts.Length} host lane(s), {hosts.Count(lane => lane.isPaused)} paused");

        return new { hosts };

        // A lane the read found no item for is held, as the claim holds any kind but Post Content Processing.
        bool IsHeld(string hostKey, string lane)
        {
            return heldByHost.GetValueOrDefault((hostKey, lane), true);
        }
    }

    /// <summary>Lifts a host's pause through <see cref="ScfdEngine.UnpauseHostAsync"/>.</summary>
    internal static async Task<object> UnpauseHostAsync(
        ScfdEngine engine,
        PipelinesRequest request,
        TextWriter error,
        CancellationToken ct)
    {
        var before = (await engine.UnpauseHostAsync(request.Host!, request.Lane, ct)).ValueOrRefuse();
        var now = before.AtUtc;
        string scope = before.Lane is null ? "every lane" : $"lane {before.Lane}";
        var cleared = new List<string>();
        foreach (var lane in before.Lanes)
        {
            var parts = new List<string>();
            if (lane.PausedUntilUtc is { } until)
            {
                cleared.Add($"{lane.Lane}.pausedUntilUtc");
                parts.Add($"the lane's pause until {Utc(until)}{(until > now ? "" : " (already over)")}");
            }
            if (lane.ConsecutiveFailures != 0)
            {
                cleared.Add($"{lane.Lane}.consecutiveFailures");
                parts.Add($"{lane.ConsecutiveFailures} failure(s) in a row");
            }
            if (parts.Count > 0)
                await error.WriteLineAsync($"{before.HostKey}/{lane.Lane}: cleared {string.Join(" and ", parts)}"
                    + (lane.LastChallengeType is { } challenge ? $" (last challenge {challenge}, kept)" : ""));
        }

        if (before.HostPausedUntilUtc is { } paused)
        {
            cleared.Add("hostPausedUntilUtc");
            await error.WriteLineAsync($"{before.HostKey}: cleared the host's pause until {Utc(paused)}{(paused > now ? "" : " (already over)")}");
        }
        if (before.RetryAfterUntilUtc is { } retry)
        {
            cleared.Add("retryAfterUntilUtc");
            await error.WriteLineAsync($"{before.HostKey}: cleared the host's Retry-After until {Utc(retry)}{(retry > now ? "" : " (already over)")}");
        }
        string? pauseReasonType = before.PauseReasonType is { } stored ? HostPauseReason(stored) : null;
        if (pauseReasonType is not null)
        {
            cleared.Add("pauseReasonType");
            await error.WriteLineAsync($"{before.HostKey}: cleared the host's pause reason ({pauseReasonType})");
        }

        await error.WriteLineAsync(before.WasPaused
            ? $"{before.HostKey}: pause lifted on {scope} and the host; the next claim may proceed"
            : $"{before.HostKey}: nothing paused on {scope} or the host; nothing to lift"
              + (cleared.Count > 0 ? $" (cleared {cleared.Count} stale value(s))" : ""));

        return new
        {
            host = before.HostKey,
            lane = before.Lane,
            wasPaused = before.WasPaused,
            before = new
            {
                lanes = before.Lanes.Select(lane => new
                {
                    lane = lane.Lane,
                    pausedUntilUtc = lane.PausedUntilUtc,
                    consecutiveFailures = lane.ConsecutiveFailures,
                    lastChallengeType = lane.LastChallengeType?.ToString(),
                }).ToArray(),
                hostPausedUntilUtc = before.HostPausedUntilUtc,
                retryAfterUntilUtc = before.RetryAfterUntilUtc,
                pauseReasonType,
            },
            cleared,
        };
    }

    internal static async Task<object> PaceAsync(
        IRegistrationBroker registry,
        IRunBroker runs,
        PipelinesRequest request,
        TextWriter error,
        CancellationToken ct)
    {
        var source = Resolve(await ReadContentSourcesAsync(registry, ct), request.ContentSource!);
        var health = (await runs.SetReadingPaceAsync(source.ContentSource.Id, request.Ms!.Value, ct)).ValueOrRefuse();
        await error.WriteLineAsync($"{source.Label}: host {health.HostKey} reads at least {health.MinDelayMs} ms apart, for every source on that host");

        return new { contentSourceId = source.ContentSource.Id, host = health.HostKey, minDelayMs = health.MinDelayMs };
    }

    /// <summary>Spells a host's stored pause reason as its fetch outcome's camelCase wire value.</summary>
    private static string HostPauseReason(string stored)
    {
        return SnakeCaseEnum<FetchOutcomeType>.ReadStored(stored) is { } outcome
            ? EnumNameMapper<FetchOutcomeType>.ToLabel(outcome, CaseStyle.Camel) : stored;
    }

    private static string Utc(DateTimeOffset value)
    {
        return value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm'Z'", CultureInfo.InvariantCulture);
    }

    private static string Label(ContentSourceModel source)
    {
        return source.Key ?? source.Id.ToString("D");
    }

    private static async Task<List<Entry>> ReadContentSourcesAsync(IRegistrationBroker registry, CancellationToken ct)
    {
        return [.. (await registry.GetAllContentSourcesAsync(ct)).ValueOrRefuse().Select(source => new Entry(source, Label(source)))];
    }

    private static Entry Resolve(List<Entry> all, string token)
    {
        var matches = (Guid.TryParseExact(token, "D", out var id)
            ? all.Where(entry => entry.ContentSource.Id == id)
            : all.Where(entry => string.Equals(entry.Label, token, StringComparison.OrdinalIgnoreCase))).ToList();
        return matches switch
        {
            [] => throw new VerbRefusal($"No source matches '{token}'."),
            [var only] => only,
            _ => throw new VerbRefusal($"'{token}' matches {matches.Count} sources ({string.Join(", ", matches.OrderBy(entry => entry.ContentSource.Id).Select(entry => entry.ContentSource.Id.ToString("D")))}); "
                + "name one by its id."),
        };
    }

    private sealed record Entry(ContentSourceModel ContentSource, string Label);
}
