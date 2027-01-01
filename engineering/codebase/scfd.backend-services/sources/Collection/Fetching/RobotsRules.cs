using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Evaluates the matching robots groups with longest-path and allow-on-tie precedence.</summary>
internal sealed class RobotsRules
{
    /// <summary>Holds the longest <c>Crawl-delay</c> obeyed as stated.</summary>
    internal static readonly TimeSpan MaximumCrawlDelay = TimeSpan.FromDays(1);

    private readonly IReadOnlyList<Rule[]> _readings;

    private RobotsRules(IReadOnlyList<Rule[]> readings, TimeSpan? delay)
    {
        _readings = readings;
        CrawlDelay = delay;
    }

    internal TimeSpan? CrawlDelay { get; }

    internal bool IsAllowed(Uri uri)
    {
        string path = NormalizePath(uri.GetComponents(UriComponents.PathAndQuery, UriFormat.UriEscaped));
        if (!path.StartsWith('/'))
            path = "/" + path;
        string encoded = EncodeReserved(path);
        // Each reading and each length can only add a refusal, so no newly read rule opens a refused path.
        return _readings.All(rules =>
        {
            var matched = rules.Where(rule => rule.IsMatch(rule.IsAllow ? path : encoded)).ToArray();

            return IsAllowedBy(matched, rule => rule.Length) && IsAllowedBy(matched, rule => rule.LiteralLength)
                && IsAllowedBy(matched, rule => rule.EncodedLength);
        });
    }

    private static bool IsAllowedBy(Rule[] matched, Func<Rule, int> length)
    {
        return matched.OrderByDescending(length).ThenByDescending(rule => rule.IsAllow).FirstOrDefault()?.IsAllow
            ?? true;
    }

    internal static RobotsRules Parse(string text, string userAgent)
    {
        var groups = new List<Group>();
        Group? group = null;
        bool sawDirective = false;
        foreach (string raw in text.Split(['\n', '\r']))
        {
            string line = raw.Split('#', 2)[0].Trim().TrimStart('\uFEFF');
            int colon = line.IndexOf(':');

            if (colon <= 0)
                continue;

            string key = line[..colon].Trim();
            string value = line[(colon + 1)..].Trim();

            if (key.Equals("user-agent", StringComparison.OrdinalIgnoreCase))
            {
                if (group is null || sawDirective)
                {
                    group = new Group();
                    groups.Add(group);
                    sawDirective = false;
                }
                group.Agents.Add(value);
                continue;
            }
            if (group is null)
                continue;

            bool isAllow = key.Equals("allow", StringComparison.OrdinalIgnoreCase);

            // Only these end a run of user-agent lines: a Sitemap or unknown line does not split a group.
            if (isAllow || key.Equals("disallow", StringComparison.OrdinalIgnoreCase))
            {
                sawDirective = true;
                // A leading * and encoded reserved characters are read on Disallow only: on Allow they would open paths.
                if (value.StartsWith('/') || !isAllow && value.StartsWith('*'))
                    group.Rules.Add(new Rule(NormalizePath(value), isAllow));
            }
            else if (key.Equals("crawl-delay", StringComparison.OrdinalIgnoreCase))
            {
                sawDirective = true;
                if (double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double delay)
                    && double.IsFinite(delay) && delay >= 0)
                    group.Delay = TimeSpan.FromSeconds(Math.Min(delay, MaximumCrawlDelay.TotalSeconds));
            }
        }

        string product = userAgent.Split('/', ' ', '(')[0];
        // Names are read as written and again without a version or star; a path has to pass both readings.
        Group[][] readings =
        [
            Matching(groups, product, agent => agent),
            Matching(groups, product, agent => agent == "*" ? agent : agent.Split('/', ' ', '*')[0]),
        ];

        return new RobotsRules(readings.Select(reading => reading.SelectMany(item => item.Rules).ToArray()).ToArray(),
            readings.SelectMany(reading => reading).Select(item => item.Delay).Max());
    }

    private static Group[] Matching(
        IReadOnlyList<Group> groups,
        string product,
        Func<string, string> name)
    {
        var matches = groups.Select(item => (Group: item, Specificity: item.Agents.Select(name)
            .Select(agent => agent == "*" ? 0 : product.Contains(agent, StringComparison.OrdinalIgnoreCase) && agent.Length > 0 ? agent.Length : -1)
            .DefaultIfEmpty(-1).Max())).Where(item => item.Specificity >= 0).ToArray();
        int best = matches.Select(item => item.Specificity).DefaultIfEmpty(-1).Max();

        return matches.Where(item => item.Specificity == best).Select(item => item.Group).ToArray();
    }

    private static string EncodeReserved(string path)
    {
        return string.Concat(path.Select(character => "[]:@!'(),;".Contains(character)
            ? "%" + ((int)character).ToString("X2", CultureInfo.InvariantCulture) : character.ToString()));
    }

    private static string NormalizePath(string value)
    {
        var builder = new StringBuilder(value.Length);
        for (int index = 0; index < value.Length; index++)
        {
            if (value[index] == '%' && index + 2 < value.Length
                && byte.TryParse(value.AsSpan(index + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte octet))
            {
                char character = (char)octet;
                bool unreserved = char.IsAsciiLetterOrDigit(character) || character is '-' or '.' or '_' or '~';
                builder.Append(unreserved ? character.ToString() : "%" + octet.ToString("X2", CultureInfo.InvariantCulture));
                index += 2;
            }
            else if (value[index] > 127)
            {
                int length = char.IsHighSurrogate(value[index]) && index + 1 < value.Length && char.IsLowSurrogate(value[index + 1]) ? 2 : 1;
                foreach (byte octetValue in Encoding.UTF8.GetBytes(value.AsSpan(index, length).ToString()))
                    builder.Append('%').Append(octetValue.ToString("X2", CultureInfo.InvariantCulture));
                index += length - 1;
            }
            else
                builder.Append(value[index]);
        }

        return builder.ToString();
    }

    private sealed class Group
    {
        internal List<string> Agents { get; } = [];
        internal List<Rule> Rules { get; } = [];
        internal TimeSpan? Delay { get; set; }
    }

    private sealed class Rule(string pattern, bool isAllow)
    {
        private readonly Regex _pattern = new("^" + Regex.Escape((isAllow ? pattern : EncodeReserved(pattern)).TrimEnd('$')).Replace("\\*", ".*")
            + (pattern.EndsWith('$') ? "$" : string.Empty), RegexOptions.CultureInvariant | RegexOptions.NonBacktracking, Regex.InfiniteMatchTimeout);

        internal bool IsAllow { get; } = isAllow;
        internal int Length { get; } = pattern.Length;
        internal int LiteralLength { get; } = pattern.Count(character => character is not '*' and not '$');
        internal int EncodedLength { get; } = EncodeReserved(pattern).Length;

        internal bool IsMatch(string path)
        {
            return _pattern.IsMatch(path);
        }
    }
}
