using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Delivery;

namespace Scfd.Api.Subscriptions.Models;

/// <summary>Represents one parsed <c>subscriptions</c> command line.</summary>
internal sealed class SubscriptionsRequest
{
    /// <summary>Reads a <c>--set</c> selector strictly: an unknown property is refused, never dropped.</summary>
    private static readonly JsonSerializerOptions StrictWire = new(JsonOptionsConstants.Default)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private static readonly IReadOnlyDictionary<string, Form> Forms = new Dictionary<string, Form>(StringComparer.Ordinal)
    {
        ["list"] = new(["tenant"], [], []),
        ["show"] = new(["subscription", "tenant"], [], ["subscription"]),
        ["selector"] = new(["subscription", "tenant", "set", "since", "by"], [], ["subscription"]),
        ["state"] = new(["subscription", "tenant", "state"], [], ["subscription", "state"]),
        ["preview"] = new(["subscription", "tenant", "since", "samples"], [], ["subscription"]),
        ["diff"] = new(["subscription", "tenant", "against", "since", "limit"], ["counts-only", "pending"], ["subscription", "against"]),
        ["explain"] = new(["subscription", "tenant", "post"], [], ["subscription", "post"]),
        ["adopt"] = new(["into", "from", "tenant"], ["dry-run"], ["into", "from"]),
    };

    internal string Command { get; private set; } = "";
    internal string? Subscription { get; private set; }
    internal string? Tenant { get; private set; }
    internal string? By { get; private set; }
    internal string? Against { get; private set; }
    internal SubscriptionSelector? Set { get; private set; }
    internal DateTimeOffset? Since { get; private set; }
    internal SubscriptionStatus? Status { get; private set; }
    internal int? Limit { get; private set; }
    internal int? Samples { get; private set; }
    internal Guid? Post { get; private set; }
    internal IReadOnlyList<Guid> From { get; private set; } = [];
    internal bool IsCountsOnly { get; private set; }
    internal bool IsPendingIncluded { get; private set; }
    internal bool IsDryRun { get; private set; }

    internal static bool TryParse(IReadOnlyList<string> arguments, out SubscriptionsRequest request, out string? problem)
    {
        request = new();
        problem = null;

        if (arguments.Count == 0 || !Forms.TryGetValue(arguments[0], out var form))
            return false;

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var flags = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 1; index < arguments.Count; index++)
        {
            string token = arguments[index];

            if (!token.StartsWith("--", StringComparison.Ordinal) || token.Length == 2)
                return false;

            string name = token[2..];

            if (form.Flags.Contains(name))
            {
                if (!flags.Add(name))
                    return false;

                continue;
            }
            if (!form.Values.Contains(name) || index + 1 >= arguments.Count || arguments[index + 1].StartsWith("--", StringComparison.Ordinal)
                || string.IsNullOrWhiteSpace(arguments[index + 1]) || !values.TryAdd(name, arguments[++index]))
                return false;
        }

        if (form.Required.Any(name => !values.ContainsKey(name)))
            return false;

        request.Command = arguments[0];
        request.Subscription = values.GetValueOrDefault("subscription") ?? values.GetValueOrDefault("into");
        request.Tenant = values.GetValueOrDefault("tenant");
        request.By = values.GetValueOrDefault("by");
        request.Against = values.GetValueOrDefault("against");
        request.IsCountsOnly = flags.Contains("counts-only");
        request.IsPendingIncluded = flags.Contains("pending");
        request.IsDryRun = flags.Contains("dry-run");

        if (values.TryGetValue("since", out var rawSince))
        {
            if (!DateTimeOffset.TryParse(rawSince, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var since))
            {
                problem = "--since is not a date.";
                return false;
            }

            request.Since = since;
        }
        if (values.TryGetValue("limit", out var rawLimit))
        {
            if (!int.TryParse(rawLimit, NumberStyles.None, CultureInfo.InvariantCulture, out var limit) || limit < 1)
                return false;

            request.Limit = limit;
        }
        if (values.TryGetValue("samples", out var rawSamples))
        {
            if (!int.TryParse(rawSamples, NumberStyles.None, CultureInfo.InvariantCulture, out var samples))
                return false;

            request.Samples = samples;
        }
        if (values.TryGetValue("state", out var rawState))
        {
            switch (rawState.ToLowerInvariant())
            {
                case "active": request.Status = SubscriptionStatus.Active; break;
                case "suspended": request.Status = SubscriptionStatus.Suspended; break;
                case "archived": request.Status = SubscriptionStatus.Archived; break;
                default: return false;
            }
        }
        if (values.TryGetValue("post", out var rawPost))
        {
            if (!Guid.TryParseExact(rawPost, "D", out var post))
                return false;

            request.Post = post;
        }
        if (values.TryGetValue("from", out var rawFrom))
        {
            var from = new List<Guid>();
            foreach (var part in rawFrom.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!Guid.TryParseExact(part, "D", out var id))
                    return false;

                from.Add(id);
            }

            if (from.Count == 0)
                return false;

            request.From = from;
        }
        if (values.TryGetValue("set", out var rawSet))
        {
            try
            {
                request.Set = JsonSerializer.Deserialize<SubscriptionSelector>(rawSet, StrictWire);
            }
            catch (JsonException exception)
            {
                problem = "--set is not a selector: " + exception.Message;
                return false;
            }

            if (request.Set is null)
            {
                problem = "--set is not a selector.";
                return false;
            }
        }

        if (request.Command == "selector" && request.Set is null && (request.Since is not null || request.By is not null))
        {
            problem = "--since and --by belong to --set.";
            return false;
        }
        if (request.IsCountsOnly && (request.IsPendingIncluded || request.Limit is not null))
        {
            problem = "--counts-only lists no posts, so it excludes --limit and --pending.";
            return false;
        }

        return true;
    }

    private sealed record Form(string[] Values, string[] Flags, string[] Required);
}
