using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Caex;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Telegram;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Common;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Ocharo;

/// <summary>The reviewed source registry. Listing it has no network or storage side effects.</summary>
public sealed partial record OcharoPostSourceRegistry
{
    // A generic-* key is the key of that family's generic adapter from AddScfdReaders(). A source reaches its adapter
    // by family, never by the profile key: the generic adapter of the profile's family serves it, unless a named
    // adapter serves its host, and the named one wins. A generic-site channel on a host a named reader owns therefore
    // runs that reader.
    private static readonly CollectionProfile[] Profiles =
    [
        new("afisha-uz", "Afisha", 50, PostSourceFamily.Site, "web-direct"),
        new("anons-uz", "ANONS", 50, PostSourceFamily.Site, "web-direct", MaxPages: 25),
        new("craftfair-uz", "Craftfair / Hunarmand", 80, PostSourceFamily.Site, "web-direct"),
        new("uzexpocentre-uz", "Uzexpocentre", 80, PostSourceFamily.Site, "none"),
        new(CaexSourceAdapter.AdapterKey, "CAEx", 80, PostSourceFamily.Site, "none"),
        new("generic-feed", "Generic feed", 60, PostSourceFamily.Feed, "none"),
        new("generic-structured", "Generic structured page", 60, PostSourceFamily.Structured, "web-direct"),
        new("generic-site", "Generic site", 60, PostSourceFamily.Site, "web-direct"),
        new(InstagramSourceAdapter.AdapterKey, "Instagram", 80, PostSourceFamily.Instagram, "none"),
        new(TelegramSourceAdapter.AdapterKey, "Telegram", 80, PostSourceFamily.Telegram, "none", MaxPages: TelegramSourceAdapter.MaxPagesPerRun),
    ];

    /// <summary>The registry format version.</summary>
    public required string Format { get; init; }

    /// <summary>The date of the source and channel review, not the date of a collection.</summary>
    public required DateOnly ReviewedOn { get; init; }

    /// <summary>The ranked post publishers and their channels.</summary>
    public required IReadOnlyList<OcharoPostPublisher> PostPublishers { get; init; }

    /// <summary>The registry compiled into this version of the private source host.</summary>
    public static OcharoPostSourceRegistry Current { get; } = Load();

    internal IEnumerable<CollectionRoute> Routes(bool includeInstagram, IReadOnlySet<string>? postPublisherIds = null)
    {
        foreach (CollectionProfile profile in Profiles)
        {
            bool instagram = profile.Family == PostSourceFamily.Instagram;

            if (instagram && !includeInstagram)
                continue;

            // Keep the existing preset order for callers that do not select publishers.
            IEnumerable<OcharoPostPublisher> publishers = instagram && postPublisherIds is null
                ? PostPublishers.OrderBy(publisher => publisher.Id == "vfw_tashkent" ? 0 : 1) : PostPublishers;
            foreach (OcharoPostPublisher publisher in publishers)
            {
                if (postPublisherIds is not null && !postPublisherIds.Contains(publisher.Id))
                    continue;

                foreach (OcharoPostSourceChannel channel in publisher.Channels)
                    if (channel.AdapterKey == profile.Key && (postPublisherIds is not null || channel.Setup == "default"))
                        yield return new(publisher, channel, profile);
            }
        }
    }

    internal static IReadOnlyList<OcharoPostSourcePreset> DefaultPresets() => Current.Routes(includeInstagram: true)
        .GroupBy(route => route.Profile)
        .Select(routes => new OcharoPostSourcePreset(routes.Key.Key, routes.Key.Name,
            routes.Select(route => route.Channel.PipelineUrl).ToArray(), routes.Key.Authority) { Family = routes.Key.Family })
        .ToArray();

    private static OcharoPostSourceRegistry Load()
    {
        using Stream stream = typeof(OcharoPostSourceRegistry).Assembly.GetManifestResourceStream("Ocharo.EventSources.json")
            ?? throw new InvalidOperationException("The Ocharo event-source registry is missing.");
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };
        var registry = JsonSerializer.Deserialize<OcharoPostSourceRegistry>(stream, options)
            ?? throw new InvalidOperationException("The Ocharo event-source registry is empty.");
        registry.Validate();
        return registry;
    }

    internal void Validate()
    {
        var postPublisherIds = PostPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal);

        if (Format != "ocharo.event-sources.v1" || PostPublishers.Count == 0 || postPublisherIds.Count != PostPublishers.Count
            || !PostPublishers.Select(publisher => publisher.Rank).SequenceEqual(Enumerable.Range(1, PostPublishers.Count)))
            throw new InvalidOperationException("The Ocharo event-source registry format, ranks or publisher IDs are invalid.");

        var seeds = new HashSet<string>(StringComparer.Ordinal);
        foreach (OcharoPostPublisher publisher in PostPublishers)
        {
            if (!PublisherKey().IsMatch(publisher.Id) || publisher.Tier is not ("P1" or "P2" or "P3")
                || publisher.Channels.Count(channel => channel.Primary) != 1
                || publisher.Channels.Select(channel => channel.Id).Distinct(StringComparer.Ordinal).Count() != publisher.Channels.Count
                || publisher.Aggregates.Any(id => id == publisher.Id || !postPublisherIds.Contains(id)))
                throw new InvalidOperationException($"Post publisher '{publisher.Id}' is invalid.");

            foreach (OcharoPostSourceChannel channel in publisher.Channels)
            {
                CollectionProfile? profile = Profiles.SingleOrDefault(item => item.Key == channel.AdapterKey);
                bool supported = channel.Mode is "reader" or "provider";

                if (!Identifier().IsMatch(channel.Id) || !IsPublicUrl(channel.Url)
                    || channel.Relationship is not ("owned" or "related" or "cross-check" or "route")
                    || channel.Mode is not ("reader" or "provider" or "planned" or "manual" or "reference")
                    || (channel.RelatedPostPublisherId is { } related && (related == publisher.Id || !postPublisherIds.Contains(related)))
                    || (channel.EventFamily is { } family && !publisher.EventFamilies.Contains(family))
                    || (supported && (profile is null || channel.Relationship != "owned"
                        || (channel.Mode == "provider") != (profile.Family == PostSourceFamily.Instagram)
                        || (profile.Family == PostSourceFamily.Instagram && (string.IsNullOrWhiteSpace(channel.DisplayName)
                            || !InstagramPublishers.TryReadProfile(channel.PipelineUrl, out _, out _)))
                        || (profile.Family == PostSourceFamily.Telegram && !TelegramChannels.TryReadSeed(channel.PipelineUrl, out _))
                        || channel.Setup is not ("default" or "selected")
                        || !IsPublicUrl(channel.PipelineUrl, requireHttps: true)
                        || !seeds.Add(new Uri(channel.PipelineUrl).AbsoluteUri)))
                    || (!supported && (channel.AdapterKey is not null || channel.Seed is not null || channel.Setup is not null)))
                    throw new InvalidOperationException($"Channel '{publisher.Id}/{channel.Id}' is invalid.");
            }
        }
    }

    /// <summary>Names the handle the source of a channel's seed carries: a site's host, an Instagram account's username, or a
    /// Telegram channel's <c>tg:{username}</c>.</summary>
    /// <param name="family">The channel profile's source family.</param>
    /// <param name="seed">The channel's pipeline URL.</param>
    /// <param name="handle">The handle when the seed is a valid address for the family.</param>
    internal static bool TryReadHandle(PostSourceFamily family, string seed, out string handle)
    {
        handle = string.Empty;
        string username;
        switch (family)
        {
            case PostSourceFamily.Instagram:
                if (!InstagramPublishers.TryReadProfile(seed, out username, out _))
                    return false;

                handle = username;
                return true;
            case PostSourceFamily.Telegram:
                if (!TelegramChannels.TryReadSeed(seed, out username))
                    return false;

                handle = TelegramChannels.Handle(username);
                return true;
            default:
                handle = new Uri(seed).IdnHost;
                return true;
        }
    }

    private static bool IsPublicUrl(string value, bool requireHttps = false) =>
        Uri.TryCreate(value, UriKind.Absolute, out Uri? url) && url.UserInfo.Length == 0
        && (url.Scheme == Uri.UriSchemeHttps || !requireHttps && url.Scheme == Uri.UriSchemeHttp);

    /// <summary>Matches a publisher id, which is the post publisher's key: lowercase snake_case.</summary>
    [GeneratedRegex(KeyConstants.Pattern, RegexOptions.CultureInvariant)]
    private static partial Regex PublisherKey();

    /// <summary>Matches a channel id.</summary>
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex Identifier();

    /// <summary>A publisher's collection settings. <paramref name="MaxPages"/> bounds a run's listing and detail pages
    /// together; a publisher whose listing holds more events than fit in five pages takes a larger bound.</summary>
    internal sealed record CollectionProfile(string Key, string Name, int Authority, PostSourceFamily Family, string CheckPolicy,
        int MaxPages = 5)
    {
        /// <summary>Gets when the profile's capture runs; every profile takes <see cref="CaptureCadence.Default"/> unless it names its own.</summary>
        internal CaptureCadence Cadence { get; init; } = CaptureCadence.Default;
    }

    /// <summary>When a profile's capture runs, as the schedule row the provisioner declares for it.</summary>
    /// <param name="Mode">How the row decides when its work is due.</param>
    /// <param name="Cron">The cron expression for <see cref="ScheduleMode.Cron"/>.</param>
    /// <param name="Every">The interval for <see cref="ScheduleMode.Interval"/>.</param>
    /// <param name="TimeZone">The IANA time zone the cron expression reads in.</param>
    internal sealed record CaptureCadence(ScheduleMode Mode, string? Cron = null, TimeSpan? Every = null, string TimeZone = "Asia/Tashkent")
    {
        /// <summary>Gets four captures a day, at 01:00, 07:00, 13:00 and 19:00 Tashkent time, so the posts of a window reach
        /// tagging as one burst.</summary>
        internal static CaptureCadence Default { get; } = new(ScheduleMode.Cron, "0 1,7,13,19 * * *");

        /// <summary>Returns the capture schedule row, live or disabled.</summary>
        internal ScheduleDeclaration Declare(bool isEnabled) => new()
        {
            Kind = WorkKind.Capture, Mode = Mode, Cron = Cron, Every = Every, TimeZone = TimeZone, IsEnabled = isEnabled,
        };
    }

    internal sealed record CollectionRoute(OcharoPostPublisher PostPublisher, OcharoPostSourceChannel Channel, CollectionProfile Profile);
}
