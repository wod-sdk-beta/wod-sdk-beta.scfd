using System.Globalization;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Foundation.Time.Parsers;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace Scfd.Api.Pipelines.Models;

/// <summary>Represents one parsed <c>pipelines</c> command line.</summary>
internal sealed partial class PipelinesRequest
{
    private const int MaxRuns = 20;

    internal string Command { get; private set; } = "";
    internal Guid? Pipeline { get; private set; }
    internal Guid? RunId { get; private set; }
    internal string? Cron { get; private set; }
    internal string? TimeZone { get; private set; }
    internal WorkType? Type { get; private set; }
    internal string? ContentSource { get; private set; }
    internal string? Host { get; private set; }
    internal string? Lane { get; private set; }
    internal int? Ms { get; private set; }
    internal TimeSpan? Every { get; private set; }
    internal bool IsOff { get; private set; }
    internal int? Runs { get; private set; }
    internal int? After { get; private set; }
    internal bool HasAfter { get; private set; }
    internal DiscoveryWalkType? WalkType { get; private set; }
    internal int? Batch { get; private set; }
    internal int? GapMs { get; private set; }
    internal bool HasHostGap { get; private set; }
    internal int? Parallel { get; private set; }

    internal static bool TryParse(IReadOnlyList<string> arguments, out PipelinesRequest request)
    {
        request = new();

        if (arguments is not ["run" or "cancel" or "pause" or "resume" or "active" or "hosts" or "unpause-host" or "pace" or "schedule"
            or "auto-off" or "show", ..])
            return false;

        request.Command = arguments[0];
        var first = 1;
        // unpause-host names its host first, as a bare word.
        if (request.Command == "unpause-host")
        {
            if (arguments.Count < 2 || arguments[1].StartsWith('-') || string.IsNullOrWhiteSpace(arguments[1]))
                return false;

            request.Host = arguments[1].Trim();
            first = 2;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = first; index < arguments.Count; index++)
        {
            string name = arguments[index];

            if (name is "--off" or "--on")
            {
                if (!seen.Add(name))
                    return false;

                request.IsOff |= name == "--off";
                continue;
            }

            string? next = index + 1 < arguments.Count && !arguments[index + 1].StartsWith("--", StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(arguments[index + 1]) ? arguments[index + 1] : null;

            if (next is null || !seen.Add(name))
                return false;

            index++;
            switch (name)
            {
                case "--pipeline" when Guid.TryParseExact(next, "D", out var pipeline):
                    request.Pipeline = pipeline;
                    break;
                case "--run" when Guid.TryParseExact(next, "D", out var runId):
                    request.RunId = runId;
                    break;
                case "--cron" when IsCron(next):
                    request.Cron = next.Trim();
                    break;
                case "--tz" when TimeZoneInfo.TryFindSystemTimeZoneById(next, out _):
                    request.TimeZone = next;
                    break;
                case "--kind" when TryParseKind(next, out var kind):
                    request.Type = kind;
                    break;
                case "--source":
                    request.ContentSource = next;
                    break;
                case "--lane":
                    request.Lane = next.Trim();
                    break;
                case "--ms" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var ms):
                    request.Ms = ms;
                    break;
                case "--every" when TryParseDuration(next, out var every):
                    request.Every = every;
                    break;
                case "--walk" when SnakeCaseEnum<DiscoveryWalkType>.TryParse(next, out var walk):
                    request.WalkType = walk;
                    break;
                case "--batch" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var batch):
                    request.Batch = batch;
                    break;
                case "--parallel" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var parallel):
                    request.Parallel = parallel;
                    break;
                case "--gap-ms" when string.Equals(next, "host", StringComparison.OrdinalIgnoreCase):
                    request.HasHostGap = true;
                    break;
                case "--gap-ms" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var gapMs):
                    request.GapMs = gapMs;
                    break;
                case "--after" when TryParseAfter(next, out var after):
                    request.After = after;
                    request.HasAfter = true;
                    break;
                case "--runs" when int.TryParse(next, NumberStyles.None, CultureInfo.InvariantCulture, out var runs) && runs <= MaxRuns:
                    request.Runs = runs;
                    break;
                default:
                    return false;
            }
        }

        return request.Command switch
        {
            "run" => seen.IsSubsetOf(["--pipeline", "--kind"]) && request.Pipeline is not null,
            "cancel" => seen.IsSubsetOf(["--run"]) && request.RunId is not null,
            "pause" or "resume" => seen.IsSubsetOf(["--pipeline"]) && request.Pipeline is not null,
            "active" or "hosts" => seen.Count == 0,
            "unpause-host" => seen.IsSubsetOf(["--lane"]) && request.Host is not null,
            "pace" => seen.IsSubsetOf(["--source", "--ms"]) && request.ContentSource is not null && request.Ms is not null,
            "schedule" => seen.IsSubsetOf(["--pipeline", "--kind", "--every", "--cron", "--tz", "--off", "--on", "--walk", "--batch", "--gap-ms", "--parallel"])
                && request.Pipeline is not null && request.Type is not null
                // One cadence at most; with neither, --off or --on switches the stored row.
                && !(seen.Contains("--every") && seen.Contains("--cron")) && (!seen.Contains("--tz") || seen.Contains("--cron"))
                && !(seen.Contains("--off") && seen.Contains("--on"))
                && (seen.Contains("--every") || seen.Contains("--cron") || seen.Contains("--off") || seen.Contains("--on"))
                && HasFlagsFittingKind(request.Type.Value, seen),
            "auto-off" => seen.IsSubsetOf(["--pipeline", "--after"]) && request.Pipeline is not null && request.HasAfter,
            _ => seen.IsSubsetOf(["--pipeline", "--runs"]) && request.Pipeline is not null,
        };
    }

    /// <summary>Reads whether the stage flags given belong to the kind.</summary>
    private static bool HasFlagsFittingKind(WorkType kind, HashSet<string> seen)
    {
        return (!seen.Contains("--walk") || kind == WorkType.PostPreviewCapture)
            && (!seen.Contains("--batch") || kind == WorkType.PostFollowUpCapture)
            && (!seen.Contains("--parallel") || kind == WorkType.PostFollowUpCapture)
            && (!seen.Contains("--gap-ms") || kind is WorkType.PostPreviewCapture or WorkType.PostFollowUpCapture);
    }

    /// <summary>Reads a duration as the verb spells it: <c>15m</c>, <c>2h30m</c> or <c>01:00:00</c>.</summary>
    /// <param name="value">The argument.</param>
    /// <param name="duration">The duration when the argument is one.</param>
    /// <returns>Whether the argument is a duration.</returns>
    internal static bool TryParseDuration(string? value, out TimeSpan duration)
    {
        duration = default;

        if (string.IsNullOrWhiteSpace(value))
            return false;
        if (value.Contains(':'))
            return TimeSpan.TryParse(value, CultureInfo.InvariantCulture, out duration);
        if (DurationRegex().Match(value) is not { Success: true } match)
            return false;

        long Part(string group)
        {
            return match.Groups[group].Success ? long.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture) : 0;
        }

        duration = TimeSpan.FromSeconds(Part("d") * 86400 + Part("h") * 3600 + Part("m") * 60 + Part("s"));
        return duration > TimeSpan.Zero;
    }

    /// <summary>Reads <c>--after</c>: a count from 0 to 1000, or <c>default</c> for no value of its own.</summary>
    private static bool TryParseAfter(string value, out int? after)
    {
        after = null;

        if (string.Equals(value, "default", StringComparison.OrdinalIgnoreCase))
            return true;
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count > PipelineAutoOff.MaxAfter)
            return false;

        after = count;
        return true;
    }

    /// <summary>Reads <c>--cron</c> as the scheduler does.</summary>
    private static bool IsCron(string value)
    {
        int fields = value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;

        return fields is 5 or 6 && CronExpressions.TryParse(value, out _);
    }

    private static bool TryParseKind(string value, out WorkType kind)
    {
        return SnakeCaseEnum<WorkType>.TryParse(value, out kind) && SchedulableByVerb.Contains(kind);
    }

    private static readonly HashSet<WorkType> SchedulableByVerb =
        [WorkType.Capture, WorkType.Check, WorkType.Refresh, WorkType.PostPreviewCapture, WorkType.PostFollowUpCapture];

    [GeneratedRegex(@"^(?:(?<d>\d{1,5})d)?(?:(?<h>\d{1,5})h)?(?:(?<m>\d{1,6})m)?(?:(?<s>\d{1,7})s)?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex DurationRegex();
}
