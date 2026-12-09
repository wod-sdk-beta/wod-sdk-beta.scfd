using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using WoW.Two.Sdk.Beta.Be.Foundation.Identifiers;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Caex;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Telegram;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Instagram.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.SocialMedia.Telegram.Constants;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents Ocharo's reviewed source registry.</summary>
public sealed partial record OcharoPostSourceRegistry
{
    // A generic-* key is the key of the generic adapter of one read method from AddScfdReaders(). A source reaches its
    // adapter by type and read method, never by the profile key: the generic adapter of the source's read method serves
    // it, unless a named adapter serves its host, and the named one wins. A generic-site channel on a host a named reader
    // owns therefore runs that reader.
    private static readonly CollectionProfile[] Profiles =
    [
        new("afisha-uz", "Afisha", PostSourceType.Web, PostSourceReadMethod.Page, "web-direct"),
        new("anons-uz", "ANONS", PostSourceType.Web, PostSourceReadMethod.Page, "web-direct", MaxPages: 25),
        new("craftfair-uz", "Craftfair / Hunarmand", PostSourceType.Web, PostSourceReadMethod.Page, "web-direct"),
        new("uzexpocentre-uz", "Uzexpocentre", PostSourceType.Web, PostSourceReadMethod.Page, "none"),
        new(CaexSourceAdapter.AdapterKey, "CAEx", PostSourceType.Web, PostSourceReadMethod.Page, "none"),
        new("generic-feed", "Generic feed", PostSourceType.Web, PostSourceReadMethod.Feed, "none"),
        new("generic-page", "Generic page", PostSourceType.Web, PostSourceReadMethod.Page, "web-direct"),
        new("generic-site", "Generic site", PostSourceType.Web, PostSourceReadMethod.Sitemap, "web-direct"),
        new(InstagramSourceAdapter.AdapterKey, "Instagram", PostSourceType.Instagram, PostSourceReadMethod.Api, "none"),
        new(TelegramSourceAdapter.AdapterKey, "Telegram", PostSourceType.Telegram, PostSourceReadMethod.Page, "none", MaxPages: TelegramSourceAdapter.MaxPagesPerRun),
    ];

    /// <summary>Gets the registry format version.</summary>
    public required string Format { get; init; }

    /// <summary>Gets the date of the source and channel review.</summary>
    public required DateOnly ReviewedOn { get; init; }

    /// <summary>Gets the ranked post publishers and their channels.</summary>
    public required IReadOnlyList<OcharoPostPublisher> PostPublishers { get; init; }

    /// <summary>Gets the bundled source registry.</summary>
    public static OcharoPostSourceRegistry Current { get; } = Load();

    internal IEnumerable<CollectionRoute> Routes(bool includeInstagram, IReadOnlySet<string>? postPublisherIds = null)
    {
        foreach (CollectionProfile profile in Profiles)
        {
            bool instagram = profile.Type == PostSourceType.Instagram;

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

    /// <summary>Returns the routes <see cref="Routes"/> gives that the instance registers (<see cref="OcharoRegisteredSources.Current"/>
    /// unless another set is passed): the view the catalog and setup read, while <see cref="Routes"/> keeps returning every route.</summary>
    /// <param name="includeInstagram">Whether Instagram channels are listed before the registered set filters them.</param>
    /// <param name="postPublisherIds">The publishers to select, or none for the default channels of every publisher.</param>
    /// <param name="registered">The registered set, or none for the instance's.</param>
    internal IEnumerable<CollectionRoute> RegisteredRoutes(bool includeInstagram, IReadOnlySet<string>? postPublisherIds = null,
        OcharoRegisteredSources? registered = null)
    {
        registered ??= OcharoRegisteredSources.Current;

        return Routes(includeInstagram, postPublisherIds).Where(registered.Includes);
    }

    internal static IReadOnlyList<OcharoPostSourcePreset> DefaultPresets() => Current.Routes(includeInstagram: true)
        .GroupBy(route => route.Profile)
        .Select(routes => new OcharoPostSourcePreset(routes.Key.Key, routes.Key.Name,
            routes.Select(route => route.Channel.PipelineUrl).ToArray()) { Type = routes.Key.Type, ReadMethod = routes.Key.ReadMethod })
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
                        || (channel.Mode == "provider") != (profile.Type == PostSourceType.Instagram)
                        || (profile.Type == PostSourceType.Instagram && (string.IsNullOrWhiteSpace(channel.DisplayName)
                            || !InstagramPublishers.TryReadProfile(channel.PipelineUrl, out _, out _)))
                        || (profile.Type == PostSourceType.Telegram && !TelegramChannels.TryReadSeed(channel.PipelineUrl, out _))
                        || channel.Setup is not ("default" or "selected")
                        || !IsPublicUrl(channel.PipelineUrl, requireHttps: true)
                        || !seeds.Add(new Uri(channel.PipelineUrl).AbsoluteUri)))
                    || (!supported && (channel.AdapterKey is not null || channel.Seed is not null || channel.Setup is not null)))
                    throw new InvalidOperationException($"Channel '{publisher.Id}/{channel.Id}' is invalid.");
            }
        }
    }

    /// <summary>Names the address the source of a channel's seed carries: <c>https://www.instagram.com/{username}/</c> for an
    /// Instagram account, <c>https://t.me/{username}</c> for a Telegram channel, the seed itself for a feed, and the site's root
    /// for any other web source.</summary>
    /// <param name="profile">The channel's collection profile.</param>
    /// <param name="seed">The channel's pipeline URL.</param>
    /// <param name="url">The source's address when the seed is a valid address for the profile's type.</param>
    internal static bool TryReadUrl(CollectionProfile profile, string seed, out Uri url)
    {
        url = null!;
        string username;
        switch (profile.Type)
        {
            case PostSourceType.Instagram:
                if (!InstagramPublishers.TryReadProfile(seed, out username, out _))
                    return false;

                url = new Uri($"https://{InstagramConstants.Host}/{username}/");
                return true;
            case PostSourceType.Telegram:
                if (!TelegramChannels.TryReadSeed(seed, out username))
                    return false;

                url = new Uri($"https://{TelegramConstants.Host}/{username}");
                return true;
            default:
                if (!Uri.TryCreate(seed, UriKind.Absolute, out Uri? address))
                    return false;

                // A feed is its own address, declared as the registry states it, so a site and its feed on one host stay two sources.
                url = profile.ReadMethod == PostSourceReadMethod.Feed ? address : new Uri($"https://{address.IdnHost}/");
                return true;
        }
    }

    private static bool IsPublicUrl(string value, bool requireHttps = false) =>
        Uri.TryCreate(value, UriKind.Absolute, out Uri? url) && url.UserInfo.Length == 0
        && (url.Scheme == Uri.UriSchemeHttps || !requireHttps && url.Scheme == Uri.UriSchemeHttp);

    /// <summary>Matches a publisher id, which is the post publisher's key: lowercase snake_case.</summary>
    [GeneratedRegex(KeyConstants.SnakeCasePattern, RegexOptions.CultureInvariant)]
    private static partial Regex PublisherKey();

    /// <summary>Matches a channel id.</summary>
    [GeneratedRegex(KeyConstants.KebabCasePattern, RegexOptions.CultureInvariant)]
    private static partial Regex Identifier();

    /// <summary>Represents a publisher's collection settings.</summary>
    /// <remarks>The page budget covers listing and detail pages together.</remarks>
    internal sealed record CollectionProfile(string Key, string Name, PostSourceType Type, PostSourceReadMethod ReadMethod, string CheckPolicy,
        int MaxPages = 5)
    {
        /// <summary>Gets the profile's capture cadence.</summary>
        internal CaptureCadence Cadence { get; init; } = CaptureCadence.Default;
    }

    /// <summary>Represents a profile's capture cadence.</summary>
    /// <param name="ModeType">How the row decides when its work is due.</param>
    /// <param name="Cron">The cron expression for <see cref="ScheduleModeType.Cron"/>.</param>
    /// <param name="Every">The interval for <see cref="ScheduleModeType.Interval"/>.</param>
    /// <param name="TimeZone">The IANA time zone the cron expression reads in.</param>
    internal sealed record CaptureCadence(ScheduleModeType ModeType, string? Cron = null, TimeSpan? Every = null, string TimeZone = "Asia/Tashkent")
    {
        /// <summary>Gets the default capture cadence at 01:00, 07:00, 13:00 and 19:00 Tashkent time.</summary>
        internal static CaptureCadence Default { get; } = new(ScheduleModeType.Cron, "0 1,7,13,19 * * *");

        /// <summary>Returns the capture schedule row, live or disabled.</summary>
        internal ScheduleDeclaration Declare(bool isEnabled) => new()
        {
            Type = WorkType.Capture, ModeType = ModeType, Cron = Cron, Every = Every, TimeZone = TimeZone, IsEnabled = isEnabled,
        };
    }

    internal sealed record CollectionRoute(OcharoPostPublisher PostPublisher, OcharoPostSourceChannel Channel, CollectionProfile Profile);
}
