using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Validators;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Telegram;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;
using OcharoFashionFilter = WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoFashionFilter;
using OcharoPostSourceRegistry = WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoPostSourceRegistry;

namespace ScfdAdapters.Tests.Unit.Ocharo;

public sealed class OcharoRegistryTests
{
    /// <summary>A post publisher always has a description, so every registry publisher states one the publisher column holds.</summary>
    [Fact]
    public void Every_publisher_states_a_description_that_fits_the_publisher_column()
    {
        OcharoPostSourceRegistry.Current.PostPublishers.Should().OnlyContain(publisher =>
            !string.IsNullOrWhiteSpace(publisher.Description) && publisher.Description == publisher.Description.Trim()
            && publisher.Description.Length <= PostPublisherConstants.MaxDescriptionLength);
    }

    /// <summary>A channel's source key joins its publisher's key and its own id, which the source validator accepts.</summary>
    [Fact]
    public void Every_channel_yields_a_source_key_the_validator_accepts()
    {
        IValidator<PostSourceSpec> validator = new FluentValidationAdapter<PostSourceSpec>([new PostSourceSpecValidator()]);

        foreach (var publisher in OcharoPostSourceRegistry.Current.PostPublishers)
        {
            foreach (var channel in publisher.Channels)
            {
                var spec = new PostSourceSpec
                {
                    Key = $"{publisher.Id}_{channel.Id.Replace('-', '_')}",
                    PostPublisherKey = publisher.Id,
                    Name = "example.test",
                    Type = PostSourceType.Web,
                    Url = new Uri("https://example.test/"),
                    ReadMethod = PostSourceReadMethod.Page,
                };

                validator.Validate(spec).Should().BeNull($"channel '{channel.Id}' of '{publisher.Id}' yields a valid source key");
            }
        }
    }

    /// <summary>The registry declares every source address in the exact form its type takes, so the validator accepts it as stated and
    /// setup rewrites nothing: a Telegram seed is the lowercase preview page, an Instagram seed the account's own address, a feed its own
    /// address.</summary>
    [Fact]
    public void Every_route_declares_a_source_address_the_validator_accepts_exactly_as_the_registry_states_it()
    {
        IValidator<PostSourceSpec> validator = new FluentValidationAdapter<PostSourceSpec>([new PostSourceSpecValidator()]);

        foreach (var route in OcharoPostSourceRegistry.Current.Routes(includeInstagram: true))
        {
            var channel = $"{route.PostPublisher.Id}/{route.Channel.Id}";
            var spec = OcharoPostSourceProvisioner.SpecOf(route);

            spec.Should().NotBeNull(channel);
            validator.Validate(spec!).Should().BeNull($"channel '{channel}' declares {spec!.Url}");
            spec.Url.OriginalString.Should().Be(spec.Url.AbsoluteUri, channel);

            switch (route.Profile.Type)
            {
                case PostSourceType.Telegram:
                    TelegramChannels.TryReadSeed(route.Channel.PipelineUrl, out string username).Should().BeTrue(channel);
                    route.Channel.PipelineUrl.Should().Be(TelegramChannels.PreviewUrl(username), channel);
                    break;
                case PostSourceType.Instagram:
                    route.Channel.PipelineUrl.Should().Be(spec.Url.AbsoluteUri, channel);
                    break;
                default:
                    if (route.Profile.ReadMethod == PostSourceReadMethod.Feed)
                        spec.Url.OriginalString.Should().Be(route.Channel.PipelineUrl, channel);
                    break;
            }
        }
    }

    [Fact]
    public void Publisher_roles_and_event_families_are_independent_of_host_and_rank()
    {
        var registry = OcharoPostSourceRegistry.Current;
        registry.PostPublishers.Should().HaveCount(125);
        var teplo =registry.PostPublishers.Single(publisher => publisher.Id == "teplo");
        teplo.Channels.Single(channel => channel.Primary).Mode.Should().Be("reference");
        teplo.Channels.Where(channel => channel.Mode == "provider").Select(channel => channel.EventFamily)
            .Should().BeEquivalentTo(new string?[] { "teplo-market", "teplo-fest", null });
        var store = teplo.Channels.Single(channel => channel.Id == "store-pop-ups-and-reposts");
        store.Mode.Should().Be("provider");
        store.DisplayName.Should().Be("Teplo Store");
        store.EventFamily.Should().BeNull();

        var idem = registry.PostPublishers.Single(publisher => publisher.Id == "idem");
        idem.Aggregates.Should().Contain(["caex", "iticket"]);
        var venue = registry.PostPublishers.Single(publisher => publisher.Id == "caex");
        venue.Channels.Single(channel => channel.Primary).AdapterKey.Should().Be("caex-uz");
        var visa = registry.PostPublishers.Single(publisher => publisher.Id == "vfw_tashkent");
        visa.Channels.Single(channel => channel.RelatedPostPublisherId == "uzexpocentre")
            .Mode.Should().Be("reference");
    }

    [Fact]
    public void The_shipped_registry_still_validates()
    {
        var registry = OcharoPostSourceRegistry.Current;

        registry.Validate();

        registry.PostPublishers.Should().HaveCount(125);
        registry.PostPublishers.SelectMany(publisher => publisher.Channels).Count(channel => channel.Mode == "reader")
            .Should().Be(62, "the 6 named readers' channels, the 25 Wave 1 generic channels, the 10 Wave 2 Telegram channels and the 21 Wave 5 channels");
    }

    [Theory]
    [InlineData("generic-feed", PostSourceReadMethod.Feed, "none", "https://news.example.test/feed.xml")]
    [InlineData("generic-page", PostSourceReadMethod.Page, "web-direct", "https://events.example.test/calendar")]
    [InlineData("generic-site", PostSourceReadMethod.Sitemap, "web-direct", "https://venue.example.test/")]
    public void A_generic_route_is_listed_with_its_read_method_and_the_cron_capture_cadence(string key, PostSourceReadMethod readMethod,
        string checkPolicy, string url)
    {
        var registry = Registry(Channel("news", key, url));

        registry.Validate();
        var route = registry.Routes(includeInstagram: false).Should().ContainSingle().Subject;

        route.Profile.Key.Should().Be(key);
        route.Profile.Type.Should().Be(PostSourceType.Web);
        route.Profile.ReadMethod.Should().Be(readMethod);
        route.Profile.CheckPolicy.Should().Be(checkPolicy);
        route.Profile.MaxPages.Should().Be(5);
        route.Channel.PipelineUrl.Should().Be(url);
        route.Profile.Cadence.Should().Be(OcharoPostSourceRegistry.CaptureCadence.Default);
        route.Profile.Cadence.Declare(isEnabled: true).Should().BeEquivalentTo(new ScheduleDeclaration
        {
            Type = WorkType.Capture, ModeType = ScheduleModeType.Cron, Cron = "0 1,7,13,19 * * *", TimeZone = "Asia/Tashkent", IsEnabled = true,
        });
        route.Profile.Cadence.Declare(isEnabled: false).IsEnabled.Should().BeFalse();
    }

    [Fact]
    public void Every_profile_takes_the_default_capture_cadence_named_ones_included()
    {
        var registry = OcharoPostSourceRegistry.Current;
        var routes = registry.Routes(includeInstagram: true, registry.PostPublishers.Select(publisher => publisher.Id).ToHashSet()).ToArray();

        routes.Select(route => route.Profile.Key).Distinct().Should().BeEquivalentTo(
            "afisha-uz", "anons-uz", "craftfair-uz", "uzexpocentre-uz", "caex-uz", "generic-feed", "generic-page",
            "generic-site", "instagram-business-discovery", "telegram-preview");
        routes.Should().OnlyContain(route => route.Profile.Cadence == OcharoPostSourceRegistry.CaptureCadence.Default);
        var cadence = OcharoPostSourceRegistry.CaptureCadence.Default;
        (cadence.ModeType, cadence.Cron, cadence.Every, cadence.TimeZone).Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", (TimeSpan?)null, "Asia/Tashkent"));
    }

    [Fact]
    public void A_generic_channel_keeps_the_harvest_rules()
    {
        const string feed = "https://news.example.test/feed.xml";
        var invalid = new Dictionary<string, Func<OcharoPostSourceRegistry>>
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
    public void A_generic_routes_source_reaches_the_generic_adapter_of_its_family_and_a_named_host_keeps_its_reader()
    {
        using var provider = new ServiceCollection().AddScfdReaders().AddOcharoEventPostSources().BuildServiceProvider();
        var adapters = provider.GetServices<ISourceAdapter>().ToList();

        // The engine takes the last adapter that serves the source, so a named adapter wins over a generic one.
        ISourceAdapter Serving(PostSourceReadMethod readMethod, string host) => adapters.Last(adapter => adapter.CanServe(PostSource(readMethod, host)));

        var registry = Registry(
            Channel("feed", "generic-feed", "https://news.example.test/feed.xml"),
            Channel("events", "generic-page", "https://events.example.test/calendar"),
            Channel("site", "generic-site", "https://venue.example.test/"));

        var routes = registry.Routes(includeInstagram: false).ToArray();

        routes.Should().HaveCount(3);
        foreach (var route in routes)
            Serving(route.Profile.ReadMethod, new Uri(route.Channel.PipelineUrl).IdnHost).Key.Should().Be(route.Profile.Key);
        Serving(PostSourceReadMethod.Page, "afisha.uz").Key.Should().Be("afisha-uz");
    }

    [Theory]
    [InlineData("ticketon")]
    [InlineData("teplo")]
    [InlineData("unknown")]
    public async Task Invalid_or_unsupported_selection_fails_before_writing(string postPublisherId)
    {
        var registry = new FakeRegistrationBroker();
        var provisioner = new OcharoPostSourceProvisioner(registry, new FakePostSourceDeclarations(registry), Delivery(registry), registered: EverySource.Ocharo);
        (await provisioner.EnsureAsync(postPublisherIds: ["afisha", postPublisherId])).Should().BeOfType<Result<OcharoSetup>.Failure>();
        Value(await registry.ListTenantsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Publisher_selection_provisions_distinct_named_teplo_sources_without_enabling_schedules()
    {
        var registry = new FakeRegistrationBroker();
        var delivery = Delivery(registry);
        var provisioner = new OcharoPostSourceProvisioner(registry, new FakePostSourceDeclarations(registry), delivery, registered: EverySource.Ocharo);

        var setup = Value(await provisioner.EnsureAsync(enableSchedules: true, includeInstagram: true, postPublisherIds: ["teplo"]));
        var repeat = Value(await provisioner.EnsureAsync(includeInstagram: true, postPublisherIds: ["teplo"]));

        repeat.Should().BeEquivalentTo(setup);
        setup.PostSources.Should().HaveCount(3).And.OnlyContain(route => route.PostPublisherId == "teplo");
        setup.PostSources.Select(route => route.PostSourceId).Distinct().Should().HaveCount(3);
        setup.PostSources.Select(route => route.PipelineId).Distinct().Should().HaveCount(3);
        setup.PostSources.Select(route => route.SubscriptionId).Distinct().Should().HaveCount(3);

        var sources = Value(await registry.ListPostSourcesAsync());

        sources.Select(source => (source.Url.AbsolutePath.Trim('/'), source.Name)).Should().BeEquivalentTo(new (string Handle, string? Name)[]
        {
            ("teplomarket_", "Teplo Market"), ("teplofest", "Teplo Fest"), ("teplostore_2022", "Teplo Store"),
        });

        var publisher = Value(await registry.ListPostPublishersAsync()).Should().ContainSingle().Subject;

        publisher.Name.Should().Be("Teplo Store");
        sources.Should().OnlyContain(source => source.PostPublisherId == publisher.Id);
        Value(await registry.ListPipelinesAsync()).Should()
            .OnlyContain(pipeline => pipeline.Schedules.All(schedule => !schedule.IsEnabled));

        var subscriptions = Value(await delivery.ListSubscriptionsAsync(setup.TenantId));
        foreach (var route in setup.PostSources)
        {
            var context = subscriptions.Single(subscription => subscription.Id == route.SubscriptionId).Context;
            context["postPublisher"].Should().Be(route.PostPublisherId);
            context["postSourceChannel"].Should().Be(route.ChannelId);
            if (route.EventFamily is { } family) context["eventFamily"].Should().Be(family);
            else context.Should().NotContainKey("eventFamily");
        }
    }

    [Fact]
    public async Task Publisher_status_does_not_bind_to_a_legacy_domain_pipeline_with_the_same_profile_url()
    {
        var registry = new FakeRegistrationBroker();
        var provisioner = new OcharoPostSourceProvisioner(registry, new FakePostSourceDeclarations(registry), Delivery(registry), registered: EverySource.Ocharo);
        var initial = Value(await provisioner.EnsureAsync(postPublisherIds: ["afisha"]));
        var legacy = Value(await registry.DeclarePostSourceAsync(new()
        {
            Spec = PostSourceSpecs.Instagram("www.instagram.com") with { PostPublisherKey = await registry.PublisherKeyAsync("www.instagram.com") },
        }));
        var legacyPipeline = Value(await registry.DeclarePipelineAsync(new()
        {
            PostSourceId = legacy.Id,
            Scope = new() { Url = "https://www.instagram.com/teplofest/" },
        }));

        Value(await provisioner.ReadAsync(postPublisherIds: ["teplo"])).Channels.Single(channel => channel.ChannelId == "fest")
            .Pipeline.Should().BeNull();

        var setup = Value(await provisioner.EnsureAsync(includeInstagram: true, postPublisherIds: ["teplo"]));
        var status = Value(await provisioner.ReadAsync(postPublisherIds: ["teplo"]));
        var fest = status.Channels.Single(channel => channel.ChannelId == "fest").Pipeline!;

        fest.Id.Should().Be(setup.PostSources.Single(channel => channel.ChannelId == "fest").PipelineId);
        fest.Id.Should().NotBe(legacyPipeline.Id);
        Value(await registry.GetPipelineAsync(legacyPipeline.Id)).Should().BeEquivalentTo(legacyPipeline);
    }

    [Fact]
    public async Task Unselected_status_lists_a_provisioned_selected_channel_beside_the_defaults()
    {
        var registry = new FakeRegistrationBroker();
        var provisioner = new OcharoPostSourceProvisioner(registry, new FakePostSourceDeclarations(registry), Delivery(registry), registered: EverySource.Ocharo);
        Value(await provisioner.EnsureAsync(postPublisherIds: ["afisha"]));

        Value(await provisioner.ReadAsync()).Channels.Should().NotContain(channel => channel.PostPublisherId == "caex" && channel.ChannelId == "calendar");

        var caex = Value(await provisioner.EnsureAsync(postPublisherIds: ["caex"])).PostSources.Single(route => route.ChannelId == "calendar");
        var status = Value(await provisioner.ReadAsync());

        status.Channels.Single(channel => channel.PostPublisherId == "caex" && channel.ChannelId == "calendar").Pipeline!.Id.Should().Be(caex.PipelineId);
        status.Channels.Should().Contain(channel => channel.PostPublisherId == "afisha");
    }

    [Fact]
    public async Task Selected_calendar_uses_a_window_capture_and_never_probes_event_detail_links()
    {
        var registry = new FakeRegistrationBroker();
        var provisioner = new OcharoPostSourceProvisioner(registry, new FakePostSourceDeclarations(registry), Delivery(registry), registered: EverySource.Ocharo);
        var setup = Value(await provisioner.EnsureAsync(postPublisherIds: ["caex"]));

        setup.PostSources.Select(item => item.ChannelId).Should().BeEquivalentTo("calendar", "baraka-retail-fair");
        var route = setup.PostSources.Single(item => item.ChannelId == "calendar");
        route.PostPublisherId.Should().Be("caex");
        route.Seed.Should().Be("https://caexuzbekistan.com/events-calendar/");

        var source = Value(await registry.ListPostSourcesAsync()).Single(item => item.Id == route.PostSourceId);

        source.RobotsPolicyType.Should().Be(RobotsPolicyType.Obey);

        var pipeline = Value(await registry.ListPipelinesAsync()).Single(item => item.PostSourceId == route.PostSourceId);
        var schedule = pipeline.Schedules.Should().ContainSingle().Subject;
        schedule.Type.Should().Be(WorkType.Capture);
        schedule.IsEnabled.Should().BeFalse();
    }

    /// <summary>Wave 1: each registry channel that takes a generic route, the route and its pipeline seed. A feed channel
    /// seeds at its feed, a structured one at its page and a site one at the sitemap its robots.txt names, so the reader
    /// walks articles. Seeds read 2026-11-21; the Wave 1 rows are in
    /// <c>engineering/research/ocharo-source-registry.md</c>.</summary>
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

    /// <summary>The rank of the last publisher Waves 1 and 2 know; Wave 5's publishers rank above it.</summary>
    private const int LastEarlierRank = 100;

    /// <summary>The generic routes of Wave 1's publishers, ranked 1 to 100; Wave 5's are read apart below.</summary>
    private static IEnumerable<OcharoPostSourceRegistry.CollectionRoute> GenericRoutes() => OcharoPostSourceRegistry.Current
        .Routes(includeInstagram: false).Where(route => route.PostPublisher.Rank <= LastEarlierRank
            && route.Profile.Key.StartsWith("generic-", StringComparison.Ordinal));

    [Fact]
    public void Wave_1_routes_each_listed_channel_to_its_generic_profile_on_the_cron_capture_cadence()
    {
        var routes = GenericRoutes().ToArray();

        routes.Select(route => $"{route.PostPublisher.Id}/{route.Channel.Id} {route.Profile.Key} {route.Channel.PipelineUrl}")
            .Should().BeEquivalentTo(Wave1.Select(row => $"{row.Channel} {row.Route} {row.Seed}"));
        routes.Should().OnlyContain(route => route.Channel.Mode == "reader" && route.Channel.Setup == "default"
            && route.Channel.Relationship == "owned" && (route.Channel.Note ?? string.Empty).Contains("2026-11-21")
            && route.Profile.Type == PostSourceType.Web && route.Profile.Cadence == OcharoPostSourceRegistry.CaptureCadence.Default);
        foreach (var route in routes)
            route.Profile.ReadMethod.Should().Be(route.Profile.Key switch
            {
                "generic-feed" => PostSourceReadMethod.Feed, "generic-page" => PostSourceReadMethod.Page, _ => PostSourceReadMethod.Sitemap,
            });
    }

    [Fact]
    public void Wave_1_counts_per_route_are_the_feeds_structured_pages_and_sites_the_probes_found()
    {
        GenericRoutes().GroupBy(route => route.Profile.Key).ToDictionary(group => group.Key, group => group.Count())
            .Should().BeEquivalentTo(new Dictionary<string, int> { ["generic-feed"] = 7, ["generic-page"] = 1, ["generic-site"] = 17 });
        Wave1.Should().HaveCount(25);
    }

    [Fact]
    public void Wave_1_seeds_are_unique_and_https_and_follow_the_route_family_rule()
    {
        var routes = GenericRoutes().ToArray();

        routes.Select(route => route.Channel.PipelineUrl).Should().OnlyHaveUniqueItems()
            .And.OnlyContain(seed => seed.StartsWith("https://", StringComparison.Ordinal));
        foreach (var route in routes)
        {
            var channel = route.Channel;
            string where = $"{route.PostPublisher.Id}/{channel.Id}";
            switch (route.Profile.ReadMethod)
            {
                case PostSourceReadMethod.Feed:
                    channel.Seed.Should().NotBeNull(where + " seeds at its feed, not at the page that links it");
                    break;
                case PostSourceReadMethod.Page:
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
    public void Wave_1_leaves_out_the_gov_uz_channels_Ticketon_Afishas_calendar_the_newsrooms_the_related_channels_and_a_shop()
    {
        string[] newsrooms = ["uzdaily", "kabar", "yuz", "dunyo", "namangan_today", "tashkent_city"];
        // Glamour Avenue's robots.txt names a sitemap on another host, a shop's. The related channels are not owned, so none
        // passes the registry check for a reader channel.
        string[] related = ["acdf/bukhara-biennial-programme", "namangan_region/flower-festival-programme", "kfw/astana-edition-publisher"];
        var channels = OcharoPostSourceRegistry.Current.PostPublishers
            .SelectMany(publisher => publisher.Channels.Select(channel => (PostPublisher: publisher.Id, Channel: channel))).ToArray();

        var leftOut = channels.Where(row => new Uri(row.Channel.Url).Host is "gov.uz" or "www.gov.uz" || row.PostPublisher == "ticketon"
            || newsrooms.Contains(row.PostPublisher) || row.PostPublisher == "afisha" && row.Channel.Id == "calendar"
            || related.Contains($"{row.PostPublisher}/{row.Channel.Id}") || row.PostPublisher == "glamour_avenue" && row.Channel.Id == "primary").ToArray();

        leftOut.Should().HaveCountGreaterThan(related.Length + newsrooms.Length);
        // Wave 2 takes the one Telegram channel of the tashkent_city newsroom publisher; the rest of the publisher stays out.
        leftOut.Where(row => row.Channel.AdapterKey != TelegramSourceAdapter.AdapterKey).Should()
            .OnlyContain(row => row.Channel.Mode != "reader" && row.Channel.AdapterKey == null && row.Channel.Setup == null);
        channels.Where(row => related.Contains($"{row.PostPublisher}/{row.Channel.Id}")).Should()
            .HaveCount(related.Length).And.OnlyContain(row => row.Channel.Relationship == "related");
    }

    [Fact]
    public async Task Default_setup_provisions_every_Wave_1_channel_as_its_own_source_with_the_capture_cron_and_the_profiles_check()
    {
        var registry = new FakeRegistrationBroker();
        var provisioner = new OcharoPostSourceProvisioner(registry, new FakePostSourceDeclarations(registry), Delivery(registry), registered: EverySource.Ocharo);

        var setup = Value(await provisioner.EnsureAsync(enableSchedules: true));

        var wave = setup.PostSources.Where(route => route.PostSourceKey.StartsWith("generic-", StringComparison.Ordinal)
            && !Wave5PublisherIds.Contains(route.PostPublisherId)).ToArray();
        wave.Select(route => $"{route.PostPublisherId}/{route.ChannelId} {route.PostSourceKey} {route.Seed}")
            .Should().BeEquivalentTo(Wave1.Select(row => $"{row.Channel} {row.Route} {row.Seed}"));
        wave.Select(route => route.PostSourceId).Should().OnlyHaveUniqueItems();
        foreach (var route in wave)
        {
            var pipeline = Value(await registry.GetPipelineAsync(route.PipelineId));
            var capture = pipeline.Schedules.Single(row => row.Type == WorkType.Capture);
            (capture.ModeType, capture.Cron, capture.TimeZone, capture.IsEnabled)
                .Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", "Asia/Tashkent", true));
            pipeline.Schedules.Count(row => row.Type == WorkType.Check).Should().Be(route.PostSourceKey == "generic-feed" ? 0 : 1);
        }
    }

    /// <summary>Wave 2: each owned registry channel the 2026-11-21 probes routed to the Telegram preview reader, and its username.
    /// A seed is the preview page of the same channel, whatever page the registry cites.</summary>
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

    /// <summary>The probes' other four Telegram routes: channels a publisher does not own, which the registry check keeps out of reader mode.</summary>
    private static readonly string[] Wave2Related =
    [
        "fergana_region/regional-tourism-updates", "khorezm_region/regional-tourism-updates",
        "bukhara_region/regional-tourism-updates", "namangan_region/regional-tourism-updates",
    ];

    /// <summary>The Telegram routes of Wave 2's publishers, ranked 1 to 100; Wave 5's two channels are read apart below.</summary>
    private static IEnumerable<OcharoPostSourceRegistry.CollectionRoute> TelegramRoutes() => OcharoPostSourceRegistry.Current
        .Routes(includeInstagram: false).Where(route => route.PostPublisher.Rank <= LastEarlierRank
            && route.Profile.Key == TelegramSourceAdapter.AdapterKey);

    [Fact]
    public void Wave_2_routes_each_owned_telegram_channel_to_the_preview_reader_on_its_public_preview_page()
    {
        var routes = TelegramRoutes().ToArray();

        routes.Select(route => $"{route.PostPublisher.Id}/{route.Channel.Id} {route.Channel.PipelineUrl}").Should()
            .BeEquivalentTo(Wave2.Select(row => $"{row.Channel} https://t.me/s/{row.Username}"));
        routes.Should().OnlyContain(route => route.Channel.Mode == "reader" && route.Channel.Method == "reader"
            && route.Channel.Setup == "default" && route.Channel.Relationship == "owned"
            && (route.Channel.Note ?? string.Empty).Contains("Wave 2, reviewed 2026-11-21: telegram-preview")
            && route.Profile.Type == PostSourceType.Telegram && route.Profile.CheckPolicy == "none"
            && route.Profile.MaxPages == 3 && route.Profile.Cadence == OcharoPostSourceRegistry.CaptureCadence.Default);
        routes.Select(route => route.Channel.PipelineUrl).Should().OnlyHaveUniqueItems();
        foreach (var route in routes)
        {
            TelegramChannels.TryReadSeed(route.Channel.PipelineUrl, out string username).Should().BeTrue();
            OcharoPostSourceRegistry.TryReadUrl(route.Profile, route.Channel.PipelineUrl, out Uri address).Should().BeTrue();
            address.AbsoluteUri.Should().Be("https://t.me/" + username);
        }
    }

    [Fact]
    public void Wave_2_leaves_the_related_channels_and_the_ones_the_probes_could_not_read_as_they_were()
    {
        var channels = OcharoPostSourceRegistry.Current.PostPublishers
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
    public void A_related_or_misspelled_telegram_channel_fails_the_registry_check()
    {
        var invalid = new Dictionary<string, Func<OcharoPostSourceRegistry>>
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
    public async Task Default_setup_provisions_each_Wave_2_channel_as_its_own_telegram_source_on_the_shared_lane()
    {
        var registry = new FakeRegistrationBroker();
        var provisioner = new OcharoPostSourceProvisioner(registry, new FakePostSourceDeclarations(registry), Delivery(registry), registered: EverySource.Ocharo);

        var setup = Value(await provisioner.EnsureAsync(enableSchedules: true));
        var repeat = Value(await provisioner.EnsureAsync(enableSchedules: true));

        repeat.Should().BeEquivalentTo(setup);
        var wave = setup.PostSources.Where(route => route.PostSourceKey == TelegramSourceAdapter.AdapterKey
            && !Wave5PublisherIds.Contains(route.PostPublisherId)).ToArray();
        wave.Select(route => $"{route.PostPublisherId}/{route.ChannelId} {route.Seed}")
            .Should().BeEquivalentTo(Wave2.Select(row => $"{row.Channel} https://t.me/s/{row.Username}"));
        wave.Select(route => route.PostSourceId).Should().OnlyHaveUniqueItems();

        var sources = Value(await registry.ListPostSourcesAsync()).Where(source => source.Type == PostSourceType.Telegram
            && Wave2.Any(row => source.Url.AbsolutePath.Trim('/') == row.Username)).ToArray();

        sources.Select(source => source.Url.AbsolutePath.Trim('/')).Should().BeEquivalentTo(Wave2.Select(row => row.Username));
        sources.Should().OnlyContain(source => source.Permission == PostSourcePermission.Open
            && source.RobotsPolicyType == RobotsPolicyType.Obey);
        sources.Select(source => source.Name).Should().BeEquivalentTo(Wave2.Select(row => "@" + row.Username));
        var adapter = new TelegramSourceAdapter();
        sources.Should().OnlyContain(source => adapter.CanServe(source));
        foreach (var route in wave)
        {
            var pipeline = Value(await registry.GetPipelineAsync(route.PipelineId));

            pipeline.Scope.Url.Should().Be(route.Seed);
            pipeline.Limits.MaxPages.Should().Be(3);
            pipeline.Name.Should().StartWith("Telegram · @").And.EndWith(" · Ocharo");
            var capture = pipeline.Schedules.Should().ContainSingle("a preview has no deletion check").Subject;
            (capture.Type, capture.ModeType, capture.Cron, capture.TimeZone, capture.IsEnabled)
                .Should().Be((WorkType.Capture, ScheduleModeType.Cron, "0 1,7,13,19 * * *", "Asia/Tashkent", true));
            adapter.ValidatePipeline(sources.Single(source => source.Id == route.PostSourceId), pipeline.Scope, pipeline.Limits)
                .IsSuccess.Should().BeTrue("the saved pipeline passes the reader's own check");
        }
        var status = Value(await provisioner.ReadAsync());

        status.Channels.Where(channel => wave.Any(route => route.ChannelId == channel.ChannelId && route.PostPublisherId == channel.PostPublisherId))
            .Should().HaveCount(10).And.OnlyContain(channel => channel.Pipeline != null);
    }

    /// <summary>Wave 5: the publishers the 2026-11-21 SR02 screen kept and the probes routed to the generic readers or the Telegram
    /// preview reader, in the screen's order. Each is its own publisher ranked 101 and up, with one owned primary channel. A feed
    /// seeds at the feed that answered 200 with dated items, a site at the sitemap its host's robots.txt names on that host or,
    /// with none, at its listing page, and a Telegram channel at its preview. The rows are in
    /// <c>engineering/research/ocharo-source-registry.md</c>.</summary>
    private static readonly (string PostPublisher, string Route, string Seed)[] Wave5 =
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

    private static readonly HashSet<string> Wave5PublisherIds = Wave5.Select(row => row.PostPublisher).ToHashSet(StringComparer.Ordinal);

    [Fact]
    public async Task Wave_5_publishers_rank_101_and_up_and_default_setup_provisions_each_as_its_own_source_on_its_route()
    {
        // Wave 5 holds ranks 101 to 121; the Instagram profiles added after it (ranks 122 and up) are no part of it.
        var publishers = OcharoPostSourceRegistry.Current.PostPublishers
            .Where(publisher => publisher.Rank > LastEarlierRank && publisher.Rank <= LastEarlierRank + Wave5.Length).ToArray();

        publishers.Select(publisher => publisher.Id).Should().Equal(Wave5.Select(row => row.PostPublisher), "the publishers follow the screen's order");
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
        OcharoPostSourceRegistry.Current.PostPublishers.SelectMany(publisher => publisher.Channels).Where(channel => channel.Mode == "reader")
            .Select(channel => channel.PipelineUrl).Should().OnlyHaveUniqueItems().And.OnlyContain(seed => seed.StartsWith("https://", StringComparison.Ordinal));

        var registry = new FakeRegistrationBroker();
        var provisioner = new OcharoPostSourceProvisioner(registry, new FakePostSourceDeclarations(registry), Delivery(registry), registered: EverySource.Ocharo);
        var setup = Value(await provisioner.EnsureAsync(enableSchedules: true));
        var repeat = Value(await provisioner.EnsureAsync(enableSchedules: true));

        repeat.Should().BeEquivalentTo(setup);
        var wave = setup.PostSources.Where(route => Wave5PublisherIds.Contains(route.PostPublisherId)).ToArray();
        wave.Select(route => $"{route.PostPublisherId}/{route.ChannelId} {route.PostSourceKey} {route.Seed}")
            .Should().BeEquivalentTo(Wave5.Select(row => $"{row.PostPublisher}/primary {row.Route} {row.Seed}"));
        wave.Select(route => route.PostSourceId).Should().OnlyHaveUniqueItems("each channel is its own source");

        var sources = Value(await registry.ListPostSourcesAsync());
        foreach (var route in wave)
        {
            var source = sources.Single(item => item.Id == route.PostSourceId);
            (source.Type, source.ReadMethod, source.Type == PostSourceType.Telegram ? source.Url.AbsolutePath.Trim('/') : source.Url.IdnHost).Should().Be(route.PostSourceKey switch
            {
                "generic-feed" => (PostSourceType.Web, PostSourceReadMethod.Feed, new Uri(route.Seed).IdnHost),
                "generic-site" => (PostSourceType.Web, PostSourceReadMethod.Sitemap, new Uri(route.Seed).IdnHost),
                _ => (PostSourceType.Telegram, PostSourceReadMethod.Page, new Uri(route.Seed).AbsolutePath[3..]),
            }, route.PostPublisherId);

            var pipeline = Value(await registry.GetPipelineAsync(route.PipelineId));

            pipeline.Scope.Url.Should().Be(route.Seed);
            var capture = pipeline.Schedules.Single(row => row.Type == WorkType.Capture);
            (capture.ModeType, capture.Cron, capture.TimeZone, capture.IsEnabled)
                .Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", "Asia/Tashkent", true), route.PostPublisherId);
            pipeline.Schedules.Count(row => row.Type == WorkType.Check).Should().Be(route.PostSourceKey == "generic-site" ? 1 : 0, route.PostPublisherId);
        }
        var status = Value(await provisioner.ReadAsync());

        status.Channels.Where(channel => Wave5PublisherIds.Contains(channel.PostPublisherId)).Should().HaveCount(21).And.OnlyContain(channel => channel.Pipeline != null);
    }

    private static OcharoPostSourceChannel Channel(string id, string adapterKey, string url, string relationship = "owned",
        string setup = "default") => new()
    {
        Id = id, Url = url, Role = "a synthetic channel", Relationship = relationship, Mode = "reader", Method = "feed",
        Plan = "Read the synthetic channel.", AdapterKey = adapterKey, Setup = setup,
    };

    /// <summary>A registry of one synthetic publisher: its reference home page and the given reader channels.</summary>
    private static OcharoPostSourceRegistry Registry(params OcharoPostSourceChannel[] channels) => new()
    {
        Format = "ocharo.event-sources.v1", ReviewedOn = new DateOnly(2026, 11, 21),
        PostPublishers =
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

    private static PostSourceModel PostSource(PostSourceReadMethod readMethod, string host) => new()
    {
        PostPublisherId = Guid.CreateVersion7(),
        Id = Guid.NewGuid(), Key = "test_source", Name = "Test source", Type = PostSourceType.Web, Url = new Uri($"https://{host}/"), ReadMethod = readMethod,
        Permission = PostSourcePermission.Open, RobotsPolicyType = RobotsPolicyType.Obey,
        RetentionClass = "standard", CapabilityPolicy = new(),
        Status = PostSourceStatus.Active, StateSinceUtc = DateTimeOffset.UnixEpoch, CreatedAtUtc = DateTimeOffset.UnixEpoch,
    };

    private static FakeDeliveryBroker Delivery(FakeRegistrationBroker registry) =>
        new(new FakePostBroker(registry), registry, null, [new OcharoFashionFilter()]);

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
}
