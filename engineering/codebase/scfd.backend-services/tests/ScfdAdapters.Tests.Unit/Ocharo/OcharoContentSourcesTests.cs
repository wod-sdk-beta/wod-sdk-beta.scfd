using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Testing.Posts;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using OcharoFashionFilter = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoFashionFilter;
using OcharoContentSourceRegistry = WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo.OcharoContentSourceRegistry;

namespace ScfdAdapters.Tests.Unit.Ocharo;

public sealed class OcharoContentSourcesTests
{
    [Theory]
    [InlineData("Fashline 2026", "Fashion show in Tashkent", true)]
    [InlineData("Texworld Tashkent 2026", "International exhibition", true)]
    [InlineData("Atlas bayrami", "Marg‘ilon festivali", true)]
    [InlineData("Craft Fair 2026", "Applications are closed", true)]
    [InlineData("Дизайнеры: приём заявок на конкурс", "Узбекистан", true)]
    [InlineData("Ҳунармандлар кўргазмаси", "Самарқанд", true)]
    [InlineData("Silk and textile market", "Bukhara", true)]
    [InlineData("Ярмарка Park in Mall Market", "Изделия ручной работы, украшения, аксессуары", true)]
    [InlineData("HandFest", "Handmade accessory market", true)]
    [InlineData("Показ мод", "Новая коллекция", true)]
    [InlineData("Moda haftaligi", "Toshkent", true)]
    [InlineData("Minecraft conference", "A gaming event", false)]
    [InlineData("Warcraft festival", "A gaming event", false)]
    [InlineData("Craft beer festival", "A food and drink event", false)]
    [InlineData("Concert", "Live music", false)]
    [InlineData("Weekly restaurant market", "Food and drinks", false)]
    [InlineData("New designer collection", "New clothes in the shop", false)]
    public void Filter_requires_subject_and_opportunity(string title, string text, bool expected)
    {
        new OcharoFashionFilter().IsMatch(Envelope(title, text)).Should().Be(expected);
    }

    [Fact]
    public void Editorial_fashion_reports_do_not_become_event_candidates()
    {
        var envelope = Envelope("Fashion Week report", "Fashion show") with
        {
            Extras = new Dictionary<string, JsonElement>
            {
                ["schemaOrg"] = JsonSerializer.SerializeToElement(new { afisha = new { recordKind = "article" } }),
            },
        };
        new OcharoFashionFilter().IsMatch(envelope).Should().BeFalse();
        new OcharoFashionFilter().IsMatch(Envelope("Fashion Week", "Fashion show") with { Type = PostType.News }).Should().BeFalse();
    }

    [Fact]
    public async Task Setup_is_repeatable_private_filtered_and_manual_by_default()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var posts = new FakePostBroker(registry, SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(posts, registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo);
        OcharoSetup first = Value(await provisioner.EnsureAsync());
        OcharoSetup second = Value(await provisioner.EnsureAsync());

        second.Should().BeEquivalentTo(first);
        first.ContentSources.Should().HaveCount(61, "the five default named channels, the 25 Wave 1 generic channels, the 10 Wave 2 Telegram channels and the 21 Wave 5 channels");
        first.ContentSources.Select(item => item.ContentSourceId).Distinct().Should().HaveCount(60, "Afisha's two channels share a source");
        first.ContentSources[0].ContentSourceKey.Should().Be("afisha-uz");

        var sources = Value(await registry.ListContentSourcesAsync());

        sources.Should().OnlyContain(source => !source.IsAiAllowed
            && source.RobotsPolicyType == RobotsPolicyType.Obey);

        var pipelines = Value(await registry.ListPipelinesAsync());

        pipelines.Should().OnlyContain(pipeline => pipeline.AiModeType == AiModeType.Off && pipeline.Schedules.All(schedule => !schedule.IsEnabled));

        var subscriptions = Value(await delivery.ListSubscriptionsAsync(first.TenantId));

        subscriptions.Should().HaveCount(61).And.OnlyContain(item => item.FilterKey == OcharoFashionFilter.FilterKey
            && !item.Context.ContainsKey("review"));
        registry.IssuedSecrets.Should().BeEmpty();
    }

    [Fact]
    public async Task Setup_can_explicitly_enable_new_schedules()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        OcharoSetup setup = Value(await (await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo)).EnsureAsync(enableSchedules: true));
        var pipelines = Value(await registry.ListPipelinesAsync());

        pipelines.Should().OnlyContain(pipeline => pipeline.Schedules.All(schedule => schedule.IsEnabled));
    }

    [Fact]
    public async Task Setup_declares_the_capture_on_the_profiles_cron_and_the_check_on_a_day()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo, publisherIds: ["afisha", "teplo"], includeInstagram: true);

        OcharoSetup manual = Value(await provisioner.EnsureAsync(contentPublisherIds: ["afisha"]));
        OcharoSetup scheduled = Value(await provisioner.EnsureAsync(enableSchedules: true, includeInstagram: true, contentPublisherIds: ["afisha", "teplo"]));

        foreach (var route in manual.ContentSources)
        {
            var pipeline = Value(await registry.GetPipelineAsync(route.PipelineId));
            var capture = pipeline.Schedules.Single(row => row.Type == WorkType.Capture);
            (capture.ModeType, capture.Cron, capture.Every, capture.TimeZone, capture.IsEnabled)
                .Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", (TimeSpan?)null, "Asia/Tashkent", true), "the request switched the declared row on");
            var check = pipeline.Schedules.Single(row => row.Type == WorkType.Check);
            (check.ModeType, check.Cron, check.Every, check.TimeZone, check.IsEnabled)
                .Should().Be((ScheduleModeType.Interval, (string?)null, (TimeSpan?)TimeSpan.FromHours(24), "Asia/Tashkent", true));
        }
        foreach (var route in scheduled.ContentSources.Where(route => route.ContentPublisherId == "teplo"))
        {
            var capture = Value(await registry.GetPipelineAsync(route.PipelineId)).Schedules.Should().ContainSingle().Subject;

            (capture.Type, capture.ModeType, capture.Cron, capture.IsEnabled)
                .Should().Be((WorkType.Capture, ScheduleModeType.Cron, "0 1,7,13,19 * * *", false), "Instagram capture stays disabled");
        }
    }

    [Fact]
    public async Task Setup_with_schedules_keeps_the_fixed_six_hours_an_earlier_setup_declared_and_adds_the_cron_where_there_is_no_capture()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo);
        OcharoSetup earlier = Value(await provisioner.EnsureAsync(contentPublisherIds: ["afisha"]));
        var (sixHours, bare) = (earlier.ContentSources[0].PipelineId, earlier.ContentSources[1].PipelineId);
        foreach (var (id, schedules) in new (Guid, List<ScheduleDeclaration>)[]
        {
            (sixHours, [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6), TimeZone = "Asia/Tashkent", IsEnabled = false }]),
            (bare, []),
        })
        {
            var pipeline = Value(await registry.GetPipelineAsync(id));
            Value(await registry.UpdatePipelineAsync(id, new() { Name = pipeline.Name, Scope = pipeline.Scope, Schedules = schedules }));
        }

        Value(await provisioner.EnsureAsync(enableSchedules: true, contentPublisherIds: ["afisha"])).Should().BeEquivalentTo(earlier);

        var kept = Value(await registry.GetPipelineAsync(sixHours)).Schedules.Single(row => row.Type == WorkType.Capture);

        (kept.ModeType, kept.Every, kept.IsEnabled).Should().Be((ScheduleModeType.Interval, (TimeSpan?)TimeSpan.FromHours(6), true));

        var added = Value(await registry.GetPipelineAsync(bare)).Schedules.Single(row => row.Type == WorkType.Capture);

        (added.ModeType, added.Cron, added.IsEnabled).Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", true));
    }

    [Fact]
    public async Task Setup_with_schedules_switches_on_existing_pipelines_and_keeps_a_tuned_cadence()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo);
        OcharoSetup manual = Value(await provisioner.EnsureAsync(contentPublisherIds: ["afisha"]));
        PipelineModel tuned = Value(await registry.GetPipelineAsync(manual.ContentSources[0].PipelineId));
        Value(await registry.UpdatePipelineAsync(tuned.Id, new()
        {
            Name = tuned.Name, Scope = tuned.Scope,
            Schedules = tuned.Schedules.Select(row => new ScheduleDeclaration
            {
                Type = row.Type, ModeType = row.Type == WorkType.Capture ? ScheduleModeType.Interval : row.ModeType,
                Every = row.Type == WorkType.Capture ? TimeSpan.FromHours(12) : row.Every,
                TimeZone = row.TimeZone, IsEnabled = false,
            }).ToList(),
        }));

        OcharoSetup scheduled = Value(await provisioner.EnsureAsync(enableSchedules: true, contentPublisherIds: ["afisha"]));

        scheduled.Should().BeEquivalentTo(manual);

        var pipelines = Value(await registry.ListPipelinesAsync());

        pipelines.Should().OnlyContain(pipeline => pipeline.Schedules.Count > 0 && pipeline.Schedules.All(schedule => schedule.IsEnabled));
        Value(await registry.GetPipelineAsync(tuned.Id)).Schedules.Single(row => row.Type == WorkType.Capture).Every
            .Should().Be(TimeSpan.FromHours(12));
        Value(await provisioner.EnsureAsync(enableSchedules: true, contentPublisherIds: ["afisha"])).Should().BeEquivalentTo(manual);
    }

    [Fact]
    public async Task Setup_keeps_each_source_name_and_its_publisher_as_the_sync_stored_them()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo, publisherIds: ["afisha"]);
        OcharoSetup setup = Value(await provisioner.EnsureAsync(contentPublisherIds: ["afisha"]));

        var source = Value(await registry.GetContentSourceAsync(setup.ContentSources[0].ContentSourceId));
        var publishers = Value(await registry.ListContentPublishersAsync());

        publishers.Should().ContainSingle().Which.Name.Should().Be(OcharoContentSourceRegistry.Current.ContentPublishers.Single(publisher => publisher.Id == "afisha").Name);
        source.ContentPublisherId.Should().Be(publishers[0].Id);
        source.Name.Should().Be("Afisha");

        Value(await provisioner.EnsureAsync(contentPublisherIds: ["afisha"]));

        Value(await registry.GetContentSourceAsync(source.Id)).Name.Should().Be("Afisha");
        Value(await registry.ListContentPublishersAsync()).Should().ContainSingle();
    }

    [Fact]
    public async Task Setup_leaves_the_synced_source_and_publisher_names_as_reviewed()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        string[] ids = ["afisha", "anons", "caex", "uzexpocentre"];
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo, publisherIds: ids);

        OcharoSetup setup = Value(await provisioner.EnsureAsync(contentPublisherIds: ids));

        Value(await registry.ListContentPublishersAsync()).Select(publisher => publisher.Name).Should().Equal(
            "Afisha Uzbekistan", "ANONS Uzbekistan", "CAEx Uzbekistan", "Uzexpocentre");
        Value(await registry.ListContentSourcesAsync()).Select(source => (source.Url.IdnHost, source.Name)).Should().BeEquivalentTo(
        [
            ("www.afisha.uz", "Afisha"), ("anons.uz", "ANONS"), ("caexuzbekistan.com", "CAEx Calendar"),
            ("caex-barakafriday.com", "CAEx Baraka Friday"), ("www.uzexpocentre.uz", "Uzexpocentre"),
        ]);
    }

    [Fact]
    public async Task Setup_takes_the_requested_model_processing_for_new_and_existing_sources_and_otherwise_keeps_it()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo, publisherIds: ["afisha"]);

        OcharoSetup manual = Value(await provisioner.EnsureAsync(contentPublisherIds: ["afisha"], modelProcessing: ModelProcessingModeType.Manual));

        Value(await registry.ListContentSourcesAsync()).Should().ContainSingle().Which.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);

        Value(await provisioner.EnsureAsync(contentPublisherIds: ["afisha"], modelProcessing: ModelProcessingModeType.Auto)).Should().BeEquivalentTo(manual);
        Value(await registry.ListContentSourcesAsync()).Single().ModelProcessingModeType.Should().Be(ModelProcessingModeType.Auto);

        Value(await provisioner.EnsureAsync(enableSchedules: true, contentPublisherIds: ["afisha"])).Should().BeEquivalentTo(manual);
        Value(await registry.ListContentSourcesAsync()).Single().ModelProcessingModeType.Should().Be(ModelProcessingModeType.Auto);

        Value(await provisioner.EnsureAsync(contentPublisherIds: ["afisha"], modelProcessing: ModelProcessingModeType.Off)).Should().BeEquivalentTo(manual);
        Value(await registry.ListContentSourcesAsync()).Single().ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
    }

    private static PostEnvelope Envelope(string title, string text) => new()
    {
        Type = PostType.Event, Title = title, Text = text,
        Extraction = new() { NormVersion = "test@1", RulesVersion = "test@1" },
    };
    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success success
        ? success.Value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
}
