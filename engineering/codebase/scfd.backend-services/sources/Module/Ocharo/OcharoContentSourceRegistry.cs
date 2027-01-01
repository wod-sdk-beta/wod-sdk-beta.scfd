using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.Instagram.Constants;
using WoD.Sdk.Beta.Be.Eca.SocialMedia.Telegram.Constants;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.ScfdAdapters.Caex;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.ScfdAdapters.Telegram;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

/// <summary>Represents Ocharo's reviewed source registry.</summary>
public sealed partial record OcharoContentSourceRegistry
{
    // A generic-* key names the generic adapter of one read method.
    private static readonly CollectionProfile[] Profiles =
    [
        new("afisha-uz", "Afisha", PlatformInstanceType.Other, ContentSourceReadMethod.Page, "web-direct"),
        new("anons-uz", "ANONS", PlatformInstanceType.Other, ContentSourceReadMethod.Page, "web-direct", MaxPages: 25),
        new("craftfair-uz", "Craftfair / Hunarmand", PlatformInstanceType.Other, ContentSourceReadMethod.Page, "web-direct"),
        new("uzexpocentre-uz", "Uzexpocentre", PlatformInstanceType.Other, ContentSourceReadMethod.Page, "none"),
        new(CaexSourceAdapter.AdapterKey, "CAEx", PlatformInstanceType.Other, ContentSourceReadMethod.Page, "none"),
        new("generic-feed", "Generic feed", PlatformInstanceType.Other, ContentSourceReadMethod.Feed, "none"),
        new("generic-page", "Generic page", PlatformInstanceType.Other, ContentSourceReadMethod.Page, "web-direct"),
        new("generic-site", "Generic site", PlatformInstanceType.Other, ContentSourceReadMethod.Sitemap, "web-direct"),
        new(InstagramSourceAdapter.AdapterKey, "Instagram", PlatformInstanceType.Instagram, ContentSourceReadMethod.Api, "none"),
        new(TelegramSourceAdapter.AdapterKey, "Telegram", PlatformInstanceType.Telegram, ContentSourceReadMethod.Page, "none", MaxPages: TelegramSourceAdapter.MaxPagesPerRun),
    ];

    /// <summary>Gets the registry format version.</summary>
    public required string Format { get; init; }

    /// <summary>Gets the date of the source and channel review.</summary>
    public required DateOnly ReviewedOn { get; init; }

    /// <summary>Gets the ranked content publishers and their channels.</summary>
    public required IReadOnlyList<OcharoContentPublisher> ContentPublishers { get; init; }

    /// <summary>Gets the bundled source registry.</summary>
    public static OcharoContentSourceRegistry Current { get; } = Load();

    internal IEnumerable<CollectionRoute> Routes(bool includeInstagram, IReadOnlySet<string>? contentPublisherIds = null)
    {
        foreach (CollectionProfile profile in Profiles)
        {
            bool instagram = profile.PlatformInstanceType == PlatformInstanceType.Instagram;

            if (instagram && !includeInstagram)
                continue;

            // Keep the existing preset order for callers that do not select publishers.
            IEnumerable<OcharoContentPublisher> publishers = instagram && contentPublisherIds is null
                ? ContentPublishers.OrderBy(publisher => publisher.Id == "vfw_tashkent" ? 0 : 1) : ContentPublishers;
            foreach (OcharoContentPublisher publisher in publishers)
            {
                if (contentPublisherIds is not null && !contentPublisherIds.Contains(publisher.Id))
                    continue;

                foreach (OcharoContentSourceChannel channel in publisher.Channels)
                    if (channel.AdapterKey == profile.Key && (contentPublisherIds is not null || channel.Setup == "default"))
                        yield return new(publisher, channel, profile);
            }
        }
    }

    /// <summary>Returns the registered subset of <see cref="Routes"/>.</summary>
    /// <param name="includeInstagram">Whether Instagram channels are listed before filtering.</param>
    /// <param name="contentPublisherIds">The publishers to select, or none for every publisher's default channels.</param>
    /// <param name="registered">The registered set, or none for the instance's.</param>
    internal IEnumerable<CollectionRoute> RegisteredRoutes(
        bool includeInstagram,
        IReadOnlySet<string>? contentPublisherIds = null,
        OcharoRegisteredSources? registered = null)
    {
        registered ??= OcharoRegisteredSources.Current;

        return Routes(includeInstagram, contentPublisherIds).Where(registered.Includes);
    }

    internal static IReadOnlyList<OcharoContentSourcePreset> DefaultPresets()
    {
        return Current.Routes(includeInstagram: true)
            .GroupBy(route => route.Profile)
            .Select(routes => new OcharoContentSourcePreset(routes.Key.Key, routes.Key.Name,
                routes.Select(route => route.Channel.PipelineUrl).ToArray()) { PlatformInstanceType = routes.Key.PlatformInstanceType, ReadMethod = routes.Key.ReadMethod })
            .ToArray();
    }

    private static OcharoContentSourceRegistry Load()
    {
        using Stream stream = typeof(OcharoContentSourceRegistry).Assembly.GetManifestResourceStream("Ocharo.EventSources.json")
            ?? throw new InvalidOperationException("The Ocharo event-source registry is missing.");
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        };
        var registry = JsonSerializer.Deserialize<OcharoContentSourceRegistry>(stream, options)
            ?? throw new InvalidOperationException("The Ocharo event-source registry is empty.");
        registry.Validate();
        return registry;
    }

    internal void Validate()
    {
        var contentPublisherIds = ContentPublishers.Select(publisher => publisher.Id).ToHashSet(StringComparer.Ordinal);

        if (Format != "ocharo.event-sources.v1" || ContentPublishers.Count == 0 || contentPublisherIds.Count != ContentPublishers.Count
            || !ContentPublishers.Select(publisher => publisher.Rank).SequenceEqual(Enumerable.Range(1, ContentPublishers.Count)))
            throw new InvalidOperationException("The Ocharo event-source registry format, ranks or publisher IDs are invalid.");

        var seeds = new HashSet<string>(StringComparer.Ordinal);
        foreach (OcharoContentPublisher publisher in ContentPublishers)
        {
            if (!PublisherKey().IsMatch(publisher.Id) || publisher.Tier is not ("P1" or "P2" or "P3")
                || publisher.Channels.Count(channel => channel.Primary) != 1
                || publisher.Channels.Select(channel => channel.Id).Distinct(StringComparer.Ordinal).Count() != publisher.Channels.Count
                || publisher.Aggregates.Any(id => id == publisher.Id || !contentPublisherIds.Contains(id)))
                throw new InvalidOperationException($"Content publisher '{publisher.Id}' is invalid.");

            foreach (OcharoContentSourceChannel channel in publisher.Channels)
            {
                CollectionProfile? profile = Profiles.SingleOrDefault(item => item.Key == channel.AdapterKey);
                bool supported = channel.Mode is "reader" or "provider";

                if (!Identifier().IsMatch(channel.Id) || !IsPublicUrl(channel.Url)
                    || channel.Relationship is not ("owned" or "related" or "cross-check" or "route")
                    || channel.Mode is not ("reader" or "provider" or "planned" or "manual" or "reference")
                    || (channel.RelatedContentPublisherId is { } related && (related == publisher.Id || !contentPublisherIds.Contains(related)))
                    || (channel.EventFamily is { } family && !publisher.EventFamilies.Contains(family))
                    || (supported && (profile is null || channel.Relationship != "owned"
                        || (channel.Mode == "provider") != (profile.PlatformInstanceType == PlatformInstanceType.Instagram)
                        || (profile.PlatformInstanceType == PlatformInstanceType.Instagram && (string.IsNullOrWhiteSpace(channel.DisplayName)
                            || !InstagramPublishers.TryReadProfile(channel.PipelineUrl, out _, out _)))
                        || (profile.PlatformInstanceType == PlatformInstanceType.Telegram && !TelegramChannels.TryReadSeed(channel.PipelineUrl, out _))
                        || channel.Setup is not ("default" or "selected")
                        || !IsPublicUrl(channel.PipelineUrl, requireHttps: true)
                        || !seeds.Add(new Uri(channel.PipelineUrl).AbsoluteUri)))
                    || (!supported && (channel.AdapterKey is not null || channel.Seed is not null || channel.Setup is not null)))
                    throw new InvalidOperationException($"Channel '{publisher.Id}/{channel.Id}' is invalid.");
            }
        }
    }

    /// <summary>Names the address the source of a channel's seed carries, by the profile's type.</summary>
    /// <param name="profile">The channel's collection profile.</param>
    /// <param name="seed">The channel's pipeline URL.</param>
    /// <param name="url">The source's address when the seed is a valid address for the profile's type.</param>
    internal static bool TryReadUrl(
        CollectionProfile profile,
        string seed,
        out Uri url)
    {
        url = null!;
        string username;
        switch (profile.PlatformInstanceType)
        {
            case PlatformInstanceType.Instagram:
                if (!InstagramPublishers.TryReadProfile(seed, out username, out _))
                    return false;

                url = new Uri($"https://{InstagramConstants.Host}/{username}/");
                return true;
            case PlatformInstanceType.Telegram:
                if (!TelegramChannels.TryReadSeed(seed, out username))
                    return false;

                url = new Uri($"https://{TelegramConstants.Host}/{username}");
                return true;
            default:
                if (!Uri.TryCreate(seed, UriKind.Absolute, out Uri? address))
                    return false;

                // A feed is its own address, declared as the registry states it, so a site and its feed on one host stay two sources.
                url = profile.ReadMethod == ContentSourceReadMethod.Feed ? address : new Uri($"https://{address.IdnHost}/");
                return true;
        }
    }

    private static bool IsPublicUrl(string value, bool requireHttps = false)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out Uri? url) && url.UserInfo.Length == 0
            && (url.Scheme == Uri.UriSchemeHttps || !requireHttps && url.Scheme == Uri.UriSchemeHttp);
    }

    /// <summary>Matches a publisher id, which is the content publisher's key: lowercase snake_case.</summary>
    [GeneratedRegex(KeyConstants.SnakeCasePattern, RegexOptions.CultureInvariant)]
    private static partial Regex PublisherKey();

    /// <summary>Matches a channel id.</summary>
    [GeneratedRegex(KeyConstants.KebabCasePattern, RegexOptions.CultureInvariant)]
    private static partial Regex Identifier();

    /// <summary>Represents a publisher's collection settings.</summary>
    /// <remarks>The page budget covers listing and detail pages together.</remarks>
    internal sealed record CollectionProfile(
        string Key,
        string Name,
        PlatformInstanceType PlatformInstanceType,
        ContentSourceReadMethod ReadMethod,
        string CheckPolicy,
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
    internal sealed record CaptureCadence(
        ScheduleModeType ModeType,
        string? Cron = null,
        TimeSpan? Every = null,
        string TimeZone = "Asia/Tashkent")
    {
        /// <summary>Gets the default capture cadence at 01:00, 07:00, 13:00 and 19:00 Tashkent time.</summary>
        internal static CaptureCadence Default { get; } = new(ScheduleModeType.Cron, "0 1,7,13,19 * * *");

        /// <summary>Returns the capture schedule row, live or disabled.</summary>
        internal ScheduleDeclaration Declare(bool isEnabled)
        {
            return new()
            {
                Type = WorkType.Capture, ModeType = ModeType, Cron = Cron, Every = Every, TimeZone = TimeZone, IsEnabled = isEnabled,
            };
        }
    }

    internal sealed record CollectionRoute(
        OcharoContentPublisher ContentPublisher,
        OcharoContentSourceChannel Channel,
        CollectionProfile Profile);
}
