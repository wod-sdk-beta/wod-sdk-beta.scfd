using WoD.Sdk.Beta.Be.Platforms.Enums;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentSources;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Telegram;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using OcharoFashionFilter = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoFashionFilter;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace ScfdAdapters.Tests.Unit.Ocharo;

public sealed class OcharoRegistryTests
{
    /// <summary>Every registry publisher states a description that fits the publisher column.</summary>
    [Fact]
    public void Current_ShouldStateDescriptionThatFitsTheColumnForEveryPublisher()
    {
        OcharoContentSourceRegistry.Current.ContentPublishers.Should().OnlyContain(publisher =>
            !string.IsNullOrWhiteSpace(publisher.Description) && publisher.Description == publisher.Description.Trim()
            && publisher.Description.Length <= ContentPublisherConstants.MaxDescriptionLength);
    }

    /// <summary>A channel's source key, its publisher's key plus its own id, passes the content source checks.</summary>
    [Fact]
    public void SpecValid_ShouldAcceptTheSourceKey_WhenKeyJoinsPublisherAndChannelIds()
    {
        foreach (var publisher in OcharoContentSourceRegistry.Current.ContentPublishers)
        {
            foreach (var channel in publisher.Channels)
            {
                var spec = new ContentSourceSpec
                {
                    Key = new ContentSourceKey($"{publisher.Id}_{channel.Id.Replace('-', '_')}"),
                    ContentPublisherKey = new OrganizationKey(publisher.Id),
                    Name = "example.test",
                    PlatformInstanceType = PlatformInstanceType.Other,
                    Url = new Uri("https://example.test/"),
                    ReadMethod = ContentSourceReadMethod.Page,
                };

                ContentSourceSpecChecks.SpecValid(spec).Should().BeEmpty($"channel '{channel.Id}' of '{publisher.Id}' yields a valid source key");
            }
        }
    }

    /// <summary>Each source address is in the exact form of its type, so setup rewrites nothing.</summary>
    [Fact]
    public void SpecOf_ShouldDeclareAcceptedAddressAsRegistryStatesIt_WhenInstagramIsIncluded()
    {
        foreach (var route in OcharoContentSourceRegistry.Current.Routes(includeInstagram: true))
        {
            var channel = $"{route.ContentPublisher.Id}/{route.Channel.Id}";
            var spec = OcharoContentSourceProvisioner.SpecOf(route);

            spec.Should().NotBeNull(channel);
            ContentSourceSpecChecks.SpecValid(spec!).Should().BeEmpty($"channel '{channel}' declares {spec!.Url}");
            spec.Url.OriginalString.Should().Be(spec.Url.AbsoluteUri, channel);

            switch (route.Profile.PlatformInstanceType)
            {
                case PlatformInstanceType.Telegram:
                    TelegramChannels.TryReadSeed(route.Channel.PipelineUrl, out string username).Should().BeTrue(channel);
                    route.Channel.PipelineUrl.Should().Be(TelegramChannels.PreviewUrl(username), channel);
                    break;
                case PlatformInstanceType.Instagram:
                    route.Channel.PipelineUrl.Should().Be(spec.Url.AbsoluteUri, channel);
                    break;
                default:
                    if (route.Profile.ReadMethod == ContentSourceReadMethod.Feed)
                        spec.Url.OriginalString.Should().Be(route.Channel.PipelineUrl, channel);
                    break;
            }
        }
    }

    [Fact]
    public void Current_ShouldStateRolesAndEventFamiliesIndependentlyOfHostAndRank()
    {
        var registry = OcharoContentSourceRegistry.Current;
        registry.ContentPublishers.Should().HaveCount(125);
        var teplo =registry.ContentPublishers.Single(publisher => publisher.Id == "teplo");
        teplo.Channels.Single(channel => channel.Primary).Mode.Should().Be("reference");
        teplo.Channels.Where(channel => channel.Mode == "provider").Select(channel => channel.EventFamily)
            .Should().BeEquivalentTo(new string?[] { "teplo-market", "teplo-fest", null });
        var store = teplo.Channels.Single(channel => channel.Id == "store-pop-ups-and-reposts");
        store.Mode.Should().Be("provider");
        store.DisplayName.Should().Be("Teplo Store");
        store.EventFamily.Should().BeNull();

        var idem = registry.ContentPublishers.Single(publisher => publisher.Id == "idem");
        idem.Aggregates.Should().Contain(["caex", "iticket"]);
        var venue = registry.ContentPublishers.Single(publisher => publisher.Id == "caex");
        venue.Channels.Single(channel => channel.Primary).AdapterKey.Should().Be("caex-uz");
        var visa = registry.ContentPublishers.Single(publisher => publisher.Id == "vfw_tashkent");
        visa.Channels.Single(channel => channel.RelatedContentPublisherId == "uzexpocentre")
            .Mode.Should().Be("reference");
    }

    [Fact]
    public void Validate_ShouldPass_WhenRegistryIsTheShippedOne()
    {
        var registry = OcharoContentSourceRegistry.Current;

        registry.Validate();

        registry.ContentPublishers.Should().HaveCount(125);
        registry.ContentPublishers.SelectMany(publisher => publisher.Channels).Count(channel => channel.Mode == "reader")
            .Should().Be(62, "the 6 named readers' channels, the 25 Wave 1 generic channels, the 10 Wave 2 Telegram channels and the 21 Wave 5 channels");
    }

    [Theory]
    [InlineData("generic-feed", ContentSourceReadMethod.Feed, "none", "https://news.example.test/feed.xml")]
    [InlineData("generic-page", ContentSourceReadMethod.Page, "web-direct", "https://events.example.test/calendar")]
    [InlineData("generic-site", ContentSourceReadMethod.Sitemap, "web-direct", "https://venue.example.test/")]
    public void Routes_ShouldListReadMethodAndCronCaptureCadence_WhenChannelTakesAGenericRoute(
        string key,
        ContentSourceReadMethod readMethod,
        string checkPolicy,
        string url)
    {
        var registry = Registry(Channel("news", key, url));

        registry.Validate();
        var route = registry.Routes(includeInstagram: false).Should().ContainSingle().Subject;

        route.Profile.Key.Should().Be(key);
        route.Profile.PlatformInstanceType.Should().Be(PlatformInstanceType.Other);
        route.Profile.ReadMethod.Should().Be(readMethod);
        route.Profile.CheckPolicy.Should().Be(checkPolicy);
        route.Profile.MaxPages.Should().Be(5);
        route.Channel.PipelineUrl.Should().Be(url);
        route.Profile.Cadence.Should().Be(OcharoContentSourceRegistry.CaptureCadence.Default);
        route.Profile.Cadence.Declare(isEnabled: true).Should().BeEquivalentTo(new ScheduleDeclaration
        {
            Type = WorkType.Capture, ModeType = ScheduleModeType.Cron, Cron = "0 1,7,13,19 * * *", TimeZone = "Asia/Tashkent", IsEnabled = true,
        });
        route.Profile.Cadence.Declare(isEnabled: false).IsEnabled.Should().BeFalse();
    }

    [Fact]
    public void Routes_ShouldGiveEveryProfileTheDefaultCaptureCadence_WhenEveryPublisherIsSelected()
    {
        var registry = OcharoContentSourceRegistry.Current;
        var routes = registry.Routes(includeInstagram: true, registry.ContentPublishers.Select(publisher => publisher.Id).ToHashSet()).ToArray();

        routes.Select(route => route.Profile.Key).Distinct().Should().BeEquivalentTo(
            "afisha-uz", "anons-uz", "craftfair-uz", "uzexpocentre-uz", "caex-uz", "generic-feed", "generic-page",
            "generic-site", "instagram-business-discovery", "telegram-preview");
        routes.Should().OnlyContain(route => route.Profile.Cadence == OcharoContentSourceRegistry.CaptureCadence.Default);
        var cadence = OcharoContentSourceRegistry.CaptureCadence.Default;
        (cadence.ModeType, cadence.Cron, cadence.Every, cadence.TimeZone).Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", (TimeSpan?)null, "Asia/Tashkent"));
    }

    [Fact]
    public void Validate_ShouldThrow_WhenGenericChannelBreaksAHarvestRule()
    {
        const string feed = "https://news.example.test/feed.xml";
        var invalid = new Dictionary<string, Func<OcharoContentSourceRegistry>>
        {
            ["not owned"] = () => Registry(Channel("news", "generic-feed", feed, relationship: "related")),
            ["repeated seed"] = () => Registry(Channel("a", "generic-feed", feed), Channel("b", "generic-site", feed)),
            ["not https"] = () => Registry(Channel("news", "generic-feed", "http://news.example.test/feed.xml")),
            ["no such route"] = () => Registry(Channel("news", "generic-link", "https://news.example.test/")),
            ["no setup"] = () => Registry(Channel("news", "generic-feed", feed, setup: "later")),
        };

        foreach (var (reason, build) in invalid)
            build().Invoking(registry => registry.Validate()).Should().Throw<InvalidOperationException>(reason);
    }

    [Fact]
    public void Of_ShouldServeGenericAdapterOfTheFamilyAndKeepNamedReader_WhenGenericReadersAreBound()
    {
        using var provider = new ServiceCollection().AddScfdReaders()
            .BindGenericReaders(ContentSourceReadMethod.Page, ContentSourceReadMethod.Feed, ContentSourceReadMethod.Sitemap)
            .AddOcharoEventContentSources().BuildServiceProvider();
        var readers = new SourceReaders(provider.GetServices<SourceReaderBinding>());

        ISourceAdapter Serving(
            ContentSourceReadMethod readMethod,
            string host,
            string key)
        {
            return readers.Of(ContentSource(readMethod, host) with { Key = key })!;
        }

        var registry = Registry(
            Channel("feed", "generic-feed", "https://news.example.test/feed.xml"),
            Channel("events", "generic-page", "https://events.example.test/calendar"),
            Channel("site", "generic-site", "https://venue.example.test/"));

        var routes = registry.Routes(includeInstagram: false).ToArray();

        routes.Should().HaveCount(3);
        foreach (var route in routes)
            Serving(route.Profile.ReadMethod, new Uri(route.Channel.PipelineUrl).IdnHost, "test_source").Key.Should().Be(route.Profile.Key);
        Serving(ContentSourceReadMethod.Page, "afisha.uz", AfishaContentPackage.SourceKey).Key.Should().Be("afisha-uz");
    }

    [Theory]
    [InlineData("ticketon")]
    [InlineData("teplo")]
    [InlineData("unknown")]
    public async Task EnsureAsync_ShouldFailBeforeWriting_WhenSelectionIsInvalidOrUnsupported(string contentPublisherId)
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var provisioner = await SyncedSources.OcharoAsync(registry, Delivery(registry), registered: EverySource.Ocharo);
        (await provisioner.EnsureAsync(contentPublisherIds: ["afisha", contentPublisherId])).Should().BeOfType<Result<OcharoSetup>.Failure>();
        (await registry.GetAllTenantsAsync()).ValueOrThrow().Should().BeEmpty();
    }

    [Fact]
    public async Task EnsureAsync_ShouldProvisionDistinctNamedSourcesWithSchedulesOff_WhenTeploIsSelected()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = Delivery(registry);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo, publisherIds: ["teplo"], includeInstagram: true);

        var setup = (await provisioner.EnsureAsync(enableSchedules: true, includeInstagram: true, contentPublisherIds: ["teplo"])).ValueOrThrow();
        var repeat = (await provisioner.EnsureAsync(includeInstagram: true, contentPublisherIds: ["teplo"])).ValueOrThrow();

        repeat.Should().BeEquivalentTo(setup);
        setup.ContentSources.Should().HaveCount(3).And.OnlyContain(route => route.ContentPublisherId == "teplo");
        setup.ContentSources.Select(route => route.ContentSourceId).Distinct().Should().HaveCount(3);
        setup.ContentSources.Select(route => route.PipelineId).Distinct().Should().HaveCount(3);
        setup.ContentSources.Select(route => route.SubscriptionId).Distinct().Should().HaveCount(3);

        var sources = (await registry.GetAllContentSourcesAsync()).ValueOrThrow();

        sources.Select(source => (source.Url.AbsolutePath.Trim('/'), source.Name)).Should().BeEquivalentTo(new (string Handle, string? Name)[]
        {
            ("teplomarket_", "Teplo Market"), ("teplofest", "Teplo Fest"), ("teplostore_2022", "Teplo Store"),
        });

        var publisher = (await registry.GetAllContentPublishersAsync()).ValueOrThrow().Should().ContainSingle().Subject;

        publisher.Name.Should().Be("Teplo Store");
        sources.Should().OnlyContain(source => source.ContentPublisherId == publisher.Id);
        (await registry.GetAllPipelinesAsync()).ValueOrThrow().Should()
            .OnlyContain(pipeline => pipeline.Schedules.All(schedule => !schedule.IsEnabled));

        var subscriptions = (await delivery.GetAllSubscriptionsAsync(setup.TenantId)).ValueOrThrow();
        foreach (var route in setup.ContentSources)
        {
            var context = subscriptions.Single(subscription => subscription.Id == route.SubscriptionId).Context;
            context["contentPublisher"].Should().Be(route.ContentPublisherId);
            context["contentSourceChannel"].Should().Be(route.ChannelId);
            if (route.EventFamily is { } family) context["eventFamily"].Should().Be(family);
            else context.Should().NotContainKey("eventFamily");
        }
    }

    [Fact]
    public async Task ReadAsync_ShouldNotBindToLegacyDomainPipeline_WhenItHasTheSameProfileUrl()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var provisioner = await SyncedSources.OcharoAsync(registry, Delivery(registry), registered: EverySource.Ocharo, publisherIds: ["afisha", "teplo"], includeInstagram: true);
        var initial = (await provisioner.EnsureAsync(contentPublisherIds: ["afisha"])).ValueOrThrow();
        var legacy = (await registry.DeclareContentSourceAsync(new()
        {
            Spec = ContentSourceSpecs.Instagram("www.instagram.com") with { ContentPublisherKey = await registry.PublisherKeyAsync("www.instagram.com") },
        })).ValueOrThrow();
        var legacyPipeline = (await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = legacy.Id,
            Scope = new() { Url = "https://www.instagram.com/teplofest/" },
        })).ValueOrThrow();

        (await provisioner.ReadAsync(contentPublisherIds: ["teplo"])).ValueOrThrow().Channels.Single(channel => channel.ChannelId == "fest")
            .Pipeline.Should().BeNull();

        var setup = (await provisioner.EnsureAsync(includeInstagram: true, contentPublisherIds: ["teplo"])).ValueOrThrow();
        var status = (await provisioner.ReadAsync(contentPublisherIds: ["teplo"])).ValueOrThrow();
        var fest = status.Channels.Single(channel => channel.ChannelId == "fest").Pipeline!;

        fest.Id.Should().Be(setup.ContentSources.Single(channel => channel.ChannelId == "fest").PipelineId);
        fest.Id.Should().NotBe(legacyPipeline.Id);
        (await registry.GetPipelineAsync(legacyPipeline.Id)).ValueOrThrow().Should().BeEquivalentTo(legacyPipeline);
    }

    [Fact]
    public async Task ReadAsync_ShouldListProvisionedSelectedChannelBesideDefaults_WhenNoPublisherIsSelected()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var provisioner = await SyncedSources.OcharoAsync(registry, Delivery(registry), registered: EverySource.Ocharo, publisherIds: ["afisha", "caex"]);
        (await provisioner.EnsureAsync(contentPublisherIds: ["afisha"])).ValueOrThrow();

        (await provisioner.ReadAsync()).ValueOrThrow().Channels.Should().NotContain(channel => channel.ContentPublisherId == "caex" && channel.ChannelId == "calendar");

        var caex = (await provisioner.EnsureAsync(contentPublisherIds: ["caex"])).ValueOrThrow().ContentSources.Single(route => route.ChannelId == "calendar");
        var status = (await provisioner.ReadAsync()).ValueOrThrow();

        status.Channels.Single(channel => channel.ContentPublisherId == "caex" && channel.ChannelId == "calendar").Pipeline!.Id.Should().Be(caex.PipelineId);
        status.Channels.Should().Contain(channel => channel.ContentPublisherId == "afisha");
    }

    [Fact]
    public async Task EnsureAsync_ShouldDeclareOnlyAWindowCapture_WhenCaexCalendarIsSelected()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var provisioner = await SyncedSources.OcharoAsync(registry, Delivery(registry), registered: EverySource.Ocharo);
        var setup = (await provisioner.EnsureAsync(contentPublisherIds: ["caex"])).ValueOrThrow();

        setup.ContentSources.Select(item => item.ChannelId).Should().BeEquivalentTo("calendar", "baraka-retail-fair");
        var route = setup.ContentSources.Single(item => item.ChannelId == "calendar");
        route.ContentPublisherId.Should().Be("caex");
        route.Seed.Should().Be("https://caexuzbekistan.com/events-calendar/");

        var source = (await registry.GetAllContentSourcesAsync()).ValueOrThrow().Single(item => item.Id == route.ContentSourceId);

        source.RobotsPolicyType.Should().Be(RobotsPolicyType.Obey);

        var pipeline = (await registry.GetAllPipelinesAsync()).ValueOrThrow().Single(item => item.ContentSourceId == route.ContentSourceId);
        var schedule = pipeline.Schedules.Should().ContainSingle().Subject;
        schedule.Type.Should().Be(WorkType.Capture);
        schedule.IsEnabled.Should().BeFalse();
    }

    /// <summary>Holds the Wave 1 rows of <c>engineering/research/ocharo-source-registry.md</c>: channel, route, seed.</summary>
    private static readonly (string Channel, string Route, string Seed)[] Wave1 =
    [
        ("caex/baraka-retail-fair", "generic-feed", "https://caex-barakafriday.com/feed/"),
        ("human_house/primary", "generic-feed", "https://human-house.com/feed/"),
        ("idem/festival-listings", "generic-feed", "https://idem.uz/cal/c/festival.ics"),
        ("hd_magazine/primary", "generic-feed", "https://mag.humodoc.com/ru/feed.xml"),
        ("kultura_uz/primary", "generic-feed", "https://www.kultura.uz/rss.cgi?lan=r"),
        ("spot/primary", "generic-feed", "https://www.spot.uz/ru/rss/"),
        ("expo_position/primary", "generic-feed", "https://expoposition.com/feed/"),
        ("atakent/primary", "generic-page", "https://www.atakentexpo.kz/calendar"),
        ("hunarmand/association-calls", "generic-site", "https://www.hunarmandlar.uz/sitemap.xml"),
        ("bmca_uz/primary", "generic-site", "https://texworld-apparel.uz/sitemap.xml"),
        ("bmca_uz/portfolio", "generic-site", "https://bmca.uz/sitemap.xml"),
        ("bmca_uz/apparel-sourcing", "generic-site", "https://apparel-sourcing.uz/sitemap.xml"),
        ("catexpo/primary", "generic-site", "https://fashionexpo.kz/Sitemap.xml"),
        ("idem/primary", "generic-site", "https://idem.uz/sitemap.xml"),
        ("ttysi/primary", "generic-site", "https://ttysi.uz/sitemap.xml"),
        ("mrdi/primary", "generic-site", "https://mrdi.uz/sitemap.xml"),
        ("sdtu/primary", "generic-site", "https://sdtu.uz/sitemap.xml"),
        ("visituzbek/primary", "generic-site", "https://www.visituzbek.uz/sitemap.xml"),
        ("eventflow/primary", "generic-site", "https://eventflow.uz/sitemap.xml"),
        ("biexpo/primary", "generic-site", "https://biexpo.kg/sitemap.xml"),
        ("central_asia_textile_expo/primary", "generic-site", "https://centralasiatextileexpo.com/sitemap.xml"),
        ("olbilet/primary", "generic-site", "https://olbilet.uz/sitemap.xml"),
        ("aral_school/primary", "generic-site", "https://www.aralschool.uz/sitemap.xml"),
        ("ichkari/primary", "generic-site", "https://ichkari.com/sitemap.xml"),
        ("emkp/primary", "generic-site", "https://www.emkp.org/sitemap.xml"),
    ];

    /// <summary>Holds the rank of the last publisher Waves 1 and 2 know; Wave 5's publishers rank above it.</summary>
    private const int LastEarlierRank = 100;

    /// <summary>The generic routes of Wave 1's publishers, ranked 1 to 100; Wave 5's are read apart below.</summary>
    private static IEnumerable<OcharoContentSourceRegistry.CollectionRoute> GenericRoutes()
    {
        return OcharoContentSourceRegistry.Current
            .Routes(includeInstagram: false).Where(route => route.ContentPublisher.Rank <= LastEarlierRank
                && route.Profile.Key.StartsWith("generic-", StringComparison.Ordinal));
    }

    [Fact]
    public void Routes_ShouldGiveEachWave1ChannelItsGenericProfileOnTheCronCaptureCadence()
    {
        var routes = GenericRoutes().ToArray();

        routes.Select(route => $"{route.ContentPublisher.Id}/{route.Channel.Id} {route.Profile.Key} {route.Channel.PipelineUrl}")
            .Should().BeEquivalentTo(Wave1.Select(row => $"{row.Channel} {row.Route} {row.Seed}"));
        routes.Should().OnlyContain(route => route.Channel.Mode == "reader" && route.Channel.Setup == "default"
            && route.Channel.Relationship == "owned" && (route.Channel.Note ?? string.Empty).Contains("2026-11-21")
            && route.Profile.PlatformInstanceType == PlatformInstanceType.Other && route.Profile.Cadence == OcharoContentSourceRegistry.CaptureCadence.Default);
        foreach (var route in routes)
            route.Profile.ReadMethod.Should().Be(route.Profile.Key switch
            {
                "generic-feed" => ContentSourceReadMethod.Feed, "generic-page" => ContentSourceReadMethod.Page, _ => ContentSourceReadMethod.Sitemap,
            });
    }

    [Fact]
    public void Routes_ShouldCountFeedsPagesAndSitesAsTheProbesFound_WhenRoutesAreWave1()
    {
        GenericRoutes().GroupBy(route => route.Profile.Key).ToDictionary(group => group.Key, group => group.Count())
            .Should().BeEquivalentTo(new Dictionary<string, int> { ["generic-feed"] = 7, ["generic-page"] = 1, ["generic-site"] = 17 });
        Wave1.Should().HaveCount(25);
    }

    [Fact]
    public void Routes_ShouldSeedWave1WithUniqueHttpsAddressesThatFollowTheRouteFamilyRule()
    {
        var routes = GenericRoutes().ToArray();

        routes.Select(route => route.Channel.PipelineUrl).Should().OnlyHaveUniqueItems()
            .And.OnlyContain(seed => seed.StartsWith("https://", StringComparison.Ordinal));
        foreach (var route in routes)
        {
            var channel = route.Channel;
            string where = $"{route.ContentPublisher.Id}/{channel.Id}";
            switch (route.Profile.ReadMethod)
            {
                case ContentSourceReadMethod.Feed:
                    channel.Seed.Should().NotBeNull(where + " seeds at its feed, not at the page that links it");
                    break;
                case ContentSourceReadMethod.Page:
                    channel.Seed.Should().BeNull(where + " seeds at its page");
                    break;
                default:
                    // A page seed reads one page and follows no links; a sitemap on the channel's own host walks articles.
                    channel.Seed.Should().NotBeNull(where + " seeds at a sitemap");
                    new Uri(channel.PipelineUrl).AbsolutePath.ToLowerInvariant().Should().EndWith("sitemap.xml", where);
                    new Uri(channel.PipelineUrl).Host.Replace("www.", string.Empty).Should()
                        .Be(new Uri(channel.Url).Host.Replace("www.", string.Empty), where + " reads its own host's sitemap");
                    break;
            }
        }
    }

    [Fact]
    public void Current_ShouldLeaveExcludedChannelsOutOfWave1()
    {
        string[] newsrooms = ["uzdaily", "kabar", "yuz", "dunyo", "namangan_today", "tashkent_city"];
        // Glamour Avenue's sitemap is a shop's on another host; the related channels are not owned, so none passes.
        string[] related = ["acdf/bukhara-biennial-programme", "namangan_region/flower-festival-programme", "kfw/astana-edition-publisher"];
        var channels = OcharoContentSourceRegistry.Current.ContentPublishers
            .SelectMany(publisher => publisher.Channels.Select(channel => (ContentPublisher: publisher.Id, Channel: channel))).ToArray();

        var leftOut = channels.Where(row => new Uri(row.Channel.Url).Host is "gov.uz" or "www.gov.uz" || row.ContentPublisher == "ticketon"
            || newsrooms.Contains(row.ContentPublisher) || row.ContentPublisher == "afisha" && row.Channel.Id == "calendar"
            || related.Contains($"{row.ContentPublisher}/{row.Channel.Id}") || row.ContentPublisher == "glamour_avenue" && row.Channel.Id == "primary").ToArray();

        leftOut.Should().HaveCountGreaterThan(related.Length + newsrooms.Length);
        // Wave 2 takes the one Telegram channel of the tashkent_city newsroom publisher; the rest of the publisher stays out.
        leftOut.Where(row => row.Channel.AdapterKey != TelegramSourceAdapter.AdapterKey).Should()
            .OnlyContain(row => row.Channel.Mode != "reader" && row.Channel.AdapterKey == null && row.Channel.Setup == null);
        channels.Where(row => related.Contains($"{row.ContentPublisher}/{row.Channel.Id}")).Should()
            .HaveCount(related.Length).And.OnlyContain(row => row.Channel.Relationship == "related");
    }

    [Fact]
    public async Task EnsureAsync_ShouldProvisionEveryWave1ChannelWithCaptureCronAndProfileCheck_WhenSetupIsDefault()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var provisioner = await SyncedSources.OcharoAsync(registry, Delivery(registry), registered: EverySource.Ocharo);

        var setup = (await provisioner.EnsureAsync(enableSchedules: true)).ValueOrThrow();

        var wave = setup.ContentSources.Where(route => route.ContentSourceKey.StartsWith("generic-", StringComparison.Ordinal)
            && !Wave5PublisherIds.Contains(route.ContentPublisherId)).ToArray();
        wave.Select(route => $"{route.ContentPublisherId}/{route.ChannelId} {route.ContentSourceKey} {route.Seed}")
            .Should().BeEquivalentTo(Wave1.Select(row => $"{row.Channel} {row.Route} {row.Seed}"));
        wave.Select(route => route.ContentSourceId).Should().OnlyHaveUniqueItems();
        foreach (var route in wave)
        {
            var pipeline = (await registry.GetPipelineAsync(route.PipelineId)).ValueOrThrow();
            var capture = pipeline.Schedules.Single(row => row.Type == WorkType.Capture);
            (capture.ModeType, capture.Cron, capture.TimeZone, capture.IsEnabled)
                .Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", "Asia/Tashkent", true));
            pipeline.Schedules.Count(row => row.Type == WorkType.Check).Should().Be(route.ContentSourceKey == "generic-feed" ? 0 : 1);
        }
    }

    /// <summary>Holds Wave 2: owned channels the 2026-11-21 probes routed to the Telegram reader, with usernames.</summary>
    private static readonly (string Channel, string Username)[] Wave2 =
    [
        ("uz_tourism/committee-telegram", "uzbektourismofficial"),
        ("iteca_uz/organizer-telegram", "iteca"),
        ("arts_academy/academy-telegram", "artacademyuz"),
        ("qashqadaryo_region/primary", "kashkadaryo_travel"),
        ("navoi_tourism/primary", "navoitourism"),
        ("tashkent_city/primary", "visittashkent"),
        ("goethe_uz/primary", "goetheinstituttaschkent"),
        ("twig/primary", "twig2018"),
        ("biexpo/organizer-telegram", "biexpo4you"),
        ("glamour_avenue/official-telegram", "glamour_avenue"),
    ];

    /// <summary>Holds the probes' other four Telegram routes: channels not owned, which stay out of reader mode.</summary>
    private static readonly string[] Wave2Related =
    [
        "fergana_region/regional-tourism-updates", "khorezm_region/regional-tourism-updates",
        "bukhara_region/regional-tourism-updates", "namangan_region/regional-tourism-updates",
    ];

    /// <summary>Telegram routes of Wave 2's publishers, ranked 1 to 100; Wave 5's two are read apart below.</summary>
    private static IEnumerable<OcharoContentSourceRegistry.CollectionRoute> TelegramRoutes()
    {
        return OcharoContentSourceRegistry.Current
            .Routes(includeInstagram: false).Where(route => route.ContentPublisher.Rank <= LastEarlierRank
                && route.Profile.Key == TelegramSourceAdapter.AdapterKey);
    }

    [Fact]
    public void Routes_ShouldSendEachOwnedWave2TelegramChannelToThePreviewReader()
    {
        var routes = TelegramRoutes().ToArray();

        routes.Select(route => $"{route.ContentPublisher.Id}/{route.Channel.Id} {route.Channel.PipelineUrl}").Should()
            .BeEquivalentTo(Wave2.Select(row => $"{row.Channel} https://t.me/s/{row.Username}"));
        routes.Should().OnlyContain(route => route.Channel.Mode == "reader" && route.Channel.Method == "reader"
            && route.Channel.Setup == "default" && route.Channel.Relationship == "owned"
            && (route.Channel.Note ?? string.Empty).Contains("Wave 2, reviewed 2026-11-21: telegram-preview")
            && route.Profile.PlatformInstanceType == PlatformInstanceType.Telegram && route.Profile.CheckPolicy == "none"
            && route.Profile.MaxPages == 3 && route.Profile.Cadence == OcharoContentSourceRegistry.CaptureCadence.Default);
        routes.Select(route => route.Channel.PipelineUrl).Should().OnlyHaveUniqueItems();
        foreach (var route in routes)
        {
            TelegramChannels.TryReadSeed(route.Channel.PipelineUrl, out string username).Should().BeTrue();
            OcharoContentSourceRegistry.TryReadUrl(route.Profile, route.Channel.PipelineUrl, out Uri address).Should().BeTrue();
            address.AbsoluteUri.Should().Be("https://t.me/" + username);
        }
    }

    [Fact]
    public void Current_ShouldKeepRelatedAndUnreadableChannelsManual_WhenWave2IsApplied()
    {
        var channels = OcharoContentSourceRegistry.Current.ContentPublishers
            .SelectMany(publisher => publisher.Channels.Select(channel => (Key: $"{publisher.Id}/{channel.Id}", Channel: channel)))
            .ToDictionary(row => row.Key, row => row.Channel);
        // The preview of the first redirects to its channel page; the body of the other two timed out.
        string[] unreadable = ["hunarmand/telegram-announcements", "caex/venue-telegram", "human_house/gallery-telegram"];

        foreach (string key in Wave2Related.Concat(unreadable))
            (channels[key].Mode, channels[key].Method, channels[key].AdapterKey, channels[key].Setup, channels[key].Seed)
                .Should().Be(("manual", "manual-social", (string?)null, (string?)null, (string?)null), key);
        foreach (string key in Wave2Related)
            channels[key].Relationship.Should().Be("related", "only an owned channel collects");
        Wave2.Should().HaveCount(10);
        (Wave2.Length + Wave2Related.Length).Should().Be(14, "the probe ledger routed 14 channels to telegram-preview");
    }

    [Fact]
    public void Validate_ShouldThrow_WhenTelegramChannelIsRelatedOrMisspelled()
    {
        var invalid = new Dictionary<string, Func<OcharoContentSourceRegistry>>
        {
            ["not owned"] = () => Registry(Channel("news", "telegram-preview", "https://t.me/s/demo_channel", relationship: "related")),
            ["not a preview page"] = () => Registry(Channel("news", "telegram-preview", "https://t.me/demo_channel")),
            ["a message page"] = () => Registry(Channel("news", "telegram-preview", "https://t.me/s/demo_channel/101")),
            ["a page cursor"] = () => Registry(Channel("news", "telegram-preview", "https://t.me/s/demo_channel?before=101")),
            ["another host"] = () => Registry(Channel("news", "telegram-preview", "https://telegram.example.test/s/demo_channel")),
            ["repeated seed"] = () => Registry(Channel("a", "telegram-preview", "https://t.me/s/demo_channel"),
                Channel("b", "telegram-preview", "https://t.me/s/demo_channel")),
        };

        Registry(Channel("news", "telegram-preview", "https://t.me/s/demo_channel")).Invoking(registry => registry.Validate()).Should().NotThrow();
        foreach (var (reason, build) in invalid)
            build().Invoking(registry => registry.Validate()).Should().Throw<InvalidOperationException>(reason);
    }

    [Fact]
    public async Task EnsureAsync_ShouldProvisionEachWave2ChannelAsItsOwnTelegramSource_WhenSetupIsDefault()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var provisioner = await SyncedSources.OcharoAsync(registry, Delivery(registry), registered: EverySource.Ocharo);

        var setup = (await provisioner.EnsureAsync(enableSchedules: true)).ValueOrThrow();
        var repeat = (await provisioner.EnsureAsync(enableSchedules: true)).ValueOrThrow();

        repeat.Should().BeEquivalentTo(setup);
        var wave = setup.ContentSources.Where(route => route.ContentSourceKey == TelegramSourceAdapter.AdapterKey
            && !Wave5PublisherIds.Contains(route.ContentPublisherId)).ToArray();
        wave.Select(route => $"{route.ContentPublisherId}/{route.ChannelId} {route.Seed}")
            .Should().BeEquivalentTo(Wave2.Select(row => $"{row.Channel} https://t.me/s/{row.Username}"));
        wave.Select(route => route.ContentSourceId).Should().OnlyHaveUniqueItems();

        var sources = (await registry.GetAllContentSourcesAsync()).ValueOrThrow().Where(source => source.PlatformInstanceType == PlatformInstanceType.Telegram
            && Wave2.Any(row => source.Url.AbsolutePath.Trim('/') == row.Username)).ToArray();

        sources.Select(source => source.Url.AbsolutePath.Trim('/')).Should().BeEquivalentTo(Wave2.Select(row => row.Username));
        sources.Should().OnlyContain(source => source.RobotsPolicyType == RobotsPolicyType.Obey);
        sources.Select(source => source.Name).Should().BeEquivalentTo(Wave2.Select(row => "@" + row.Username));
        var adapter = new TelegramSourceAdapter();
        sources.Should().OnlyContain(source => adapter.CanServe(source));
        foreach (var route in wave)
        {
            var pipeline = (await registry.GetPipelineAsync(route.PipelineId)).ValueOrThrow();

            pipeline.Scope.Url.Should().Be(route.Seed);
            pipeline.Limits.MaxPages.Should().Be(3);
            pipeline.Name.Should().StartWith("Telegram · @").And.EndWith(" · Ocharo");
            var capture = pipeline.Schedules.Should().ContainSingle("a preview has no deletion check").Subject;
            (capture.Type, capture.ModeType, capture.Cron, capture.TimeZone, capture.IsEnabled)
                .Should().Be((WorkType.Capture, ScheduleModeType.Cron, "0 1,7,13,19 * * *", "Asia/Tashkent", true));
            adapter.ValidatePipeline(sources.Single(source => source.Id == route.ContentSourceId), pipeline.Scope, pipeline.Limits)
                .IsSuccess.Should().BeTrue("the saved pipeline passes the reader's own check");
        }
        var status = (await provisioner.ReadAsync()).ValueOrThrow();

        status.Channels.Where(channel => wave.Any(route => route.ChannelId == channel.ChannelId && route.ContentPublisherId == channel.ContentPublisherId))
            .Should().HaveCount(10).And.OnlyContain(channel => channel.Pipeline != null);
    }

    /// <summary>Holds Wave 5: the publishers the 2026-11-21 SR02 screen kept, in its order, with route and seed.</summary>
    private static readonly (string ContentPublisher, string Route, string Seed)[] Wave5 =
    [
        ("podium_uz", "generic-site", "https://podium.uz/sitemap.xml"),
        ("tashkentdesignweek_uz", "generic-site", "https://www.tashkentdesignweek.uz/sitemap.xml"),
        ("jewelryfair_uz", "generic-site", "https://jewelryfair.uz/wp-sitemap.xml"),
        ("anhor_uz", "generic-site", "https://anhor.uz/sitemap-index.xml"),
        ("art_blog_uz", "generic-feed", "https://art-blog.uz/feed"),
        ("myticket_uz", "generic-site", "https://myticket.uz/sitemap.xml"),
        ("proart_uz", "generic-site", "https://proart.uz/"),
        ("98mag_kz", "generic-site", "https://www.98mag.kz/sitemap_index.xml"),
        ("elle_com_kz", "generic-site", "https://elle.com.kz/sitemap.xml"),
        ("esquire_kz", "generic-site", "https://esquire.kz/sitemap.xml"),
        ("weproject_media", "generic-site", "https://weproject.media/sitemap.xml"),
        ("bishkekft_com", "generic-feed", "https://bishkekft.com/feed/"),
        ("ticketon_tj", "generic-site", "https://ticketon.tj/sitemap.xml"),
        ("mffrussia_com", "generic-feed", "https://www.mffrussia.com/blog-feed.xml"),
        ("cis_fashion_ru", "generic-site", "https://cis-fashion.ru/sitemap.xml"),
        ("designoutlook_ru", "generic-site", "https://designoutlook.ru/sitemap.xml"),
        ("riamoda_ru", "generic-feed", "https://riamoda.ru/rss.xml"),
        ("exponet_ru", "generic-site", "https://exponet.ru/exhibitions/area/cis/topics/moda/dates/future/index.en.html"),
        ("styleofeurasia_com", "generic-site", "https://www.styleofeurasia.com/"),
        ("aydatuda_tg", "telegram-preview", "https://t.me/s/aydatuda"),
        ("proartworld_tg", "telegram-preview", "https://t.me/s/proartworld"),
    ];

    private static readonly HashSet<string> Wave5PublisherIds = Wave5.Select(row => row.ContentPublisher).ToHashSet(StringComparer.Ordinal);

    [Fact]
    public async Task EnsureAsync_ShouldProvisionEachWave5PublisherAsItsOwnSourceOnItsRoute_WhenSetupIsDefault()
    {
        // Wave 5 holds ranks 101 to 121; the Instagram profiles added after it (ranks 122 and up) are no part of it.
        var publishers = OcharoContentSourceRegistry.Current.ContentPublishers
            .Where(publisher => publisher.Rank > LastEarlierRank && publisher.Rank <= LastEarlierRank + Wave5.Length).ToArray();

        publishers.Select(publisher => publisher.Id).Should().Equal(Wave5.Select(row => row.ContentPublisher), "the publishers follow the screen's order");
        publishers.Select(publisher => publisher.Rank).Should().Equal(Enumerable.Range(LastEarlierRank + 1, Wave5.Length));
        publishers.Should().OnlyContain(publisher => publisher.Tier == "P3" && publisher.Aggregates.Count == 0 && publisher.EventFamilies.Count == 0
            && publisher.Channels.Count(channel => channel.Setup == "default") == 1);
        foreach (var (publisher, row) in publishers.Zip(Wave5))
        {
            var channel = publisher.Channels.Single(channel => channel.Setup == "default");
            (channel.Id, channel.Primary, channel.Relationship, channel.Mode, channel.Setup, channel.AdapterKey)
                .Should().Be(("primary", true, "owned", "reader", "default", row.Route), publisher.Id);
            channel.Note.Should().StartWith($"Wave 5, reviewed 2026-11-21: {row.Route}; ", publisher.Id);
            channel.PipelineUrl.Should().Be(row.Seed, publisher.Id);
            switch (row.Route)
            {
                case "generic-feed":
                    channel.Seed.Should().NotBeNull(publisher.Id + " seeds at its feed, not at the page that links it");
                    break;
                case "generic-site":
                    // A sitemap seed sits on the channel's own host; with none, the seed is the listing page itself.
                    if (channel.Seed is null)
                        channel.PipelineUrl.Should().Be(channel.Url, publisher.Id);
                    else
                        new Uri(channel.PipelineUrl).Host.Should().Be(new Uri(channel.Url).Host, publisher.Id + " reads its own host's sitemap");
                    break;
                default:
                    TelegramChannels.TryReadSeed(channel.PipelineUrl, out _).Should().BeTrue(publisher.Id);
                    break;
            }
        }
        OcharoContentSourceRegistry.Current.ContentPublishers.SelectMany(publisher => publisher.Channels).Where(channel => channel.Mode == "reader")
            .Select(channel => channel.PipelineUrl).Should().OnlyHaveUniqueItems().And.OnlyContain(seed => seed.StartsWith("https://", StringComparison.Ordinal));

        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var provisioner = await SyncedSources.OcharoAsync(registry, Delivery(registry), registered: EverySource.Ocharo);
        var setup = (await provisioner.EnsureAsync(enableSchedules: true)).ValueOrThrow();
        var repeat = (await provisioner.EnsureAsync(enableSchedules: true)).ValueOrThrow();

        repeat.Should().BeEquivalentTo(setup);
        var wave = setup.ContentSources.Where(route => Wave5PublisherIds.Contains(route.ContentPublisherId)).ToArray();
        wave.Select(route => $"{route.ContentPublisherId}/{route.ChannelId} {route.ContentSourceKey} {route.Seed}")
            .Should().BeEquivalentTo(Wave5.Select(row => $"{row.ContentPublisher}/primary {row.Route} {row.Seed}"));
        wave.Select(route => route.ContentSourceId).Should().OnlyHaveUniqueItems("each channel is its own source");

        var sources = (await registry.GetAllContentSourcesAsync()).ValueOrThrow();
        foreach (var route in wave)
        {
            var source = sources.Single(item => item.Id == route.ContentSourceId);
            (source.PlatformInstanceType, source.ReadMethod, source.PlatformInstanceType == PlatformInstanceType.Telegram ? source.Url.AbsolutePath.Trim('/') : source.Url.IdnHost).Should().Be(route.ContentSourceKey switch
            {
                "generic-feed" => (PlatformInstanceType.Other, ContentSourceReadMethod.Feed, new Uri(route.Seed).IdnHost),
                "generic-site" => (PlatformInstanceType.Other, ContentSourceReadMethod.Sitemap, new Uri(route.Seed).IdnHost),
                _ => (PlatformInstanceType.Telegram, ContentSourceReadMethod.Page, new Uri(route.Seed).AbsolutePath[3..]),
            }, route.ContentPublisherId);

            var pipeline = (await registry.GetPipelineAsync(route.PipelineId)).ValueOrThrow();

            pipeline.Scope.Url.Should().Be(route.Seed);
            var capture = pipeline.Schedules.Single(row => row.Type == WorkType.Capture);
            (capture.ModeType, capture.Cron, capture.TimeZone, capture.IsEnabled)
                .Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", "Asia/Tashkent", true), route.ContentPublisherId);
            pipeline.Schedules.Count(row => row.Type == WorkType.Check).Should().Be(route.ContentSourceKey == "generic-site" ? 1 : 0, route.ContentPublisherId);
        }
        var status = (await provisioner.ReadAsync()).ValueOrThrow();

        status.Channels.Where(channel => Wave5PublisherIds.Contains(channel.ContentPublisherId)).Should().HaveCount(21).And.OnlyContain(channel => channel.Pipeline != null);
    }

    private static OcharoContentSourceChannel Channel(
        string id,
        string adapterKey,
        string url,
        string relationship = "owned",
        string setup = "default")
    {
        return new()
        {
            Id = id, Url = url, Role = "a synthetic channel", Relationship = relationship, Mode = "reader",
            Method = "feed",
            Plan = "Read the synthetic channel.", AdapterKey = adapterKey, Setup = setup,
        };
    }

    /// <summary>A registry of one synthetic publisher: its reference home page and the given reader channels.</summary>
    private static OcharoContentSourceRegistry Registry(params OcharoContentSourceChannel[] channels)
    {
        return new()
        {
            Format = "ocharo.event-sources.v1", ReviewedOn = new DateOnly(2026, 11, 21),
            ContentPublishers =
            [
                new()
                {
                    Id = "synthetic", Name = "Synthetic publisher", Description = "A synthetic publisher for the test.", Rank = 1, Tier = "P1", SourceType = "Media", Coverage = "Nowhere",
                    Rationale = "A synthetic publisher.", EventFamilies = [], Aggregates = [],
                    Channels =
                    [
                        new()
                        {
                            Id = "home", Url = "https://home.example.test/", Role = "home page", Relationship = "owned", Primary = true,
                            Mode = "reference", Method = "reference", Plan = "None.",
                        },
                        .. channels,
                    ],
                },
            ],
        };
    }

    private static ContentSourceModel ContentSource(ContentSourceReadMethod readMethod, string host)
    {
        return new()
        {
            ContentPublisherId = Guid.CreateVersion7(),
            Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", PlatformInstanceType = PlatformInstanceType.Other, Url = new Uri($"https://{host}/"), ReadMethod = readMethod,
            RobotsPolicyType = RobotsPolicyType.Obey,
            RetentionClass = "standard", CapabilityPolicy = new(),
            Status = ContentSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
        };
    }

    private static FakeDeliveryBroker Delivery(FakeRegistrationBroker registry)
    {
        return new(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
    }
}
