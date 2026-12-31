using System.Text.Json;
using AwesomeAssertions;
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
    public void IsMatch_ShouldPassOnlyTextWithBothASubjectAndAnOpportunity(
        string title,
        string text,
        bool expected)
    {
        new OcharoFashionFilter().IsMatch(Envelope(title, text)).Should().Be(expected);
    }

    [Fact]
    public void IsMatch_ShouldReturnFalse_WhenPostIsAnEditorialReportOrNews()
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
    public async Task EnsureAsync_ShouldBeRepeatablePrivateFilteredAndManual_WhenOptionsAreDefault()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var posts = new FakePostBroker(registry, SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(posts, registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo);
        OcharoSetup first = (await provisioner.EnsureAsync()).ValueOrThrow();
        OcharoSetup second = (await provisioner.EnsureAsync()).ValueOrThrow();

        second.Should().BeEquivalentTo(first);
        first.ContentSources.Should().HaveCount(61, "the five default named channels, the 25 Wave 1 generic channels, the 10 Wave 2 Telegram channels and the 21 Wave 5 channels");
        first.ContentSources.Select(item => item.ContentSourceId).Distinct().Should().HaveCount(60, "Afisha's two channels share a source");
        first.ContentSources[0].ContentSourceKey.Should().Be("afisha-uz");

        var sources = (await registry.GetAllContentSourcesAsync()).ValueOrThrow();

        sources.Should().OnlyContain(source => !source.IsAiAllowed
            && source.RobotsPolicyType == RobotsPolicyType.Obey);

        var pipelines = (await registry.GetAllPipelinesAsync()).ValueOrThrow();

        pipelines.Should().OnlyContain(pipeline => pipeline.AiModeType == AiModeType.Off && pipeline.Schedules.All(schedule => !schedule.IsEnabled));

        var subscriptions = (await delivery.GetAllSubscriptionsAsync(first.TenantId)).ValueOrThrow();

        subscriptions.Should().HaveCount(61).And.OnlyContain(item => item.FilterKey == OcharoFashionFilter.FilterKey
            && !item.Context.ContainsKey("review"));
        registry.IssuedSecrets.Should().BeEmpty();
    }

    [Fact]
    public async Task EnsureAsync_ShouldEnableNewSchedules_WhenSchedulesAreRequested()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        OcharoSetup setup = (await (await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo)).EnsureAsync(enableSchedules: true)).ValueOrThrow();
        var pipelines = (await registry.GetAllPipelinesAsync()).ValueOrThrow();

        pipelines.Should().OnlyContain(pipeline => pipeline.Schedules.All(schedule => schedule.IsEnabled));
    }

    [Fact]
    public async Task EnsureAsync_ShouldDeclareCaptureOnProfileCronAndCheckDaily_WhenSourcesAreSetUp()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo, publisherIds: ["afisha", "teplo"], includeInstagram: true);

        OcharoSetup manual = (await provisioner.EnsureAsync(contentPublisherIds: ["afisha"])).ValueOrThrow();
        OcharoSetup scheduled = (await provisioner.EnsureAsync(enableSchedules: true, includeInstagram: true, contentPublisherIds: ["afisha", "teplo"])).ValueOrThrow();

        foreach (var route in manual.ContentSources)
        {
            var pipeline = (await registry.GetPipelineAsync(route.PipelineId)).ValueOrThrow();
            var capture = pipeline.Schedules.Single(row => row.Type == WorkType.Capture);
            (capture.ModeType, capture.Cron, capture.Every, capture.TimeZone, capture.IsEnabled)
                .Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", (TimeSpan?)null, "Asia/Tashkent", true), "the request switched the declared row on");
            var check = pipeline.Schedules.Single(row => row.Type == WorkType.Check);
            (check.ModeType, check.Cron, check.Every, check.TimeZone, check.IsEnabled)
                .Should().Be((ScheduleModeType.Interval, (string?)null, (TimeSpan?)TimeSpan.FromHours(24), "Asia/Tashkent", true));
        }
        foreach (var route in scheduled.ContentSources.Where(route => route.ContentPublisherId == "teplo"))
        {
            var capture = (await registry.GetPipelineAsync(route.PipelineId)).ValueOrThrow().Schedules.Should().ContainSingle().Subject;

            (capture.Type, capture.ModeType, capture.Cron, capture.IsEnabled)
                .Should().Be((WorkType.Capture, ScheduleModeType.Cron, "0 1,7,13,19 * * *", false), "Instagram capture stays disabled");
        }
    }

    [Fact]
    public async Task EnsureAsync_ShouldKeepSixHourCaptureAndAddMissingCron_WhenSchedulesAreEnabled()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo);
        OcharoSetup earlier = (await provisioner.EnsureAsync(contentPublisherIds: ["afisha"])).ValueOrThrow();
        var (sixHours, bare) = (earlier.ContentSources[0].PipelineId, earlier.ContentSources[1].PipelineId);
        foreach (var (id, schedules) in new (Guid, List<ScheduleDeclaration>)[]
        {
            (sixHours, [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6), TimeZone = "Asia/Tashkent", IsEnabled = false }]),
            (bare, []),
        })
        {
            var pipeline = (await registry.GetPipelineAsync(id)).ValueOrThrow();
            (await registry.UpdatePipelineAsync(id, new() { Name = pipeline.Name, Scope = pipeline.Scope, Schedules = schedules })).ValueOrThrow();
        }

        (await provisioner.EnsureAsync(enableSchedules: true, contentPublisherIds: ["afisha"])).ValueOrThrow().Should().BeEquivalentTo(earlier);

        var kept = (await registry.GetPipelineAsync(sixHours)).ValueOrThrow().Schedules.Single(row => row.Type == WorkType.Capture);

        (kept.ModeType, kept.Every, kept.IsEnabled).Should().Be((ScheduleModeType.Interval, (TimeSpan?)TimeSpan.FromHours(6), true));

        var added = (await registry.GetPipelineAsync(bare)).ValueOrThrow().Schedules.Single(row => row.Type == WorkType.Capture);

        (added.ModeType, added.Cron, added.IsEnabled).Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", true));
    }

    [Fact]
    public async Task EnsureAsync_ShouldSwitchOnExistingSchedulesAndKeepTunedCadence_WhenSchedulesAreRequested()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo);
        OcharoSetup manual = (await provisioner.EnsureAsync(contentPublisherIds: ["afisha"])).ValueOrThrow();
        PipelineModel tuned = (await registry.GetPipelineAsync(manual.ContentSources[0].PipelineId)).ValueOrThrow();
        (await registry.UpdatePipelineAsync(tuned.Id, new()
        {
            Name = tuned.Name, Scope = tuned.Scope,
            Schedules = tuned.Schedules.Select(row => new ScheduleDeclaration
            {
                Type = row.Type, ModeType = row.Type == WorkType.Capture ? ScheduleModeType.Interval : row.ModeType,
                Every = row.Type == WorkType.Capture ? TimeSpan.FromHours(12) : row.Every,
                TimeZone = row.TimeZone, IsEnabled = false,
            }).ToList(),
        })).ValueOrThrow();

        OcharoSetup scheduled = (await provisioner.EnsureAsync(enableSchedules: true, contentPublisherIds: ["afisha"])).ValueOrThrow();

        scheduled.Should().BeEquivalentTo(manual);

        var pipelines = (await registry.GetAllPipelinesAsync()).ValueOrThrow();

        pipelines.Should().OnlyContain(pipeline => pipeline.Schedules.Count > 0 && pipeline.Schedules.All(schedule => schedule.IsEnabled));
        (await registry.GetPipelineAsync(tuned.Id)).ValueOrThrow().Schedules.Single(row => row.Type == WorkType.Capture).Every
            .Should().Be(TimeSpan.FromHours(12));
        (await provisioner.EnsureAsync(enableSchedules: true, contentPublisherIds: ["afisha"])).ValueOrThrow().Should().BeEquivalentTo(manual);
    }

    [Fact]
    public async Task EnsureAsync_ShouldKeepSourceAndPublisherNames_WhenSetupRunsAgain()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo, publisherIds: ["afisha"]);
        OcharoSetup setup = (await provisioner.EnsureAsync(contentPublisherIds: ["afisha"])).ValueOrThrow();

        var source = (await registry.GetContentSourceAsync(setup.ContentSources[0].ContentSourceId)).ValueOrThrow();
        var publishers = (await registry.GetAllContentPublishersAsync()).ValueOrThrow();

        publishers.Should().ContainSingle().Which.Name.Should().Be(OcharoContentSourceRegistry.Current.ContentPublishers.Single(publisher => publisher.Id == "afisha").Name);
        source.ContentPublisherId.Should().Be(publishers[0].Id);
        source.Name.Should().Be("Afisha");

        (await provisioner.EnsureAsync(contentPublisherIds: ["afisha"])).ValueOrThrow();

        (await registry.GetContentSourceAsync(source.Id)).ValueOrThrow().Name.Should().Be("Afisha");
        (await registry.GetAllContentPublishersAsync()).ValueOrThrow().Should().ContainSingle();
    }

    [Fact]
    public async Task EnsureAsync_ShouldLeaveReviewedSourceAndPublisherNames_WhenSeveralPublishersAreSetUp()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        string[] ids = ["afisha", "anons", "caex", "uzexpocentre"];
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo, publisherIds: ids);

        OcharoSetup setup = (await provisioner.EnsureAsync(contentPublisherIds: ids)).ValueOrThrow();

        (await registry.GetAllContentPublishersAsync()).ValueOrThrow().Select(publisher => publisher.Name).Should().Equal(
            "Afisha Uzbekistan", "ANONS Uzbekistan", "CAEx Uzbekistan", "Uzexpocentre");
        (await registry.GetAllContentSourcesAsync()).ValueOrThrow().Select(source => (source.Url.IdnHost, source.Name)).Should().BeEquivalentTo(
        [
            ("www.afisha.uz", "Afisha"), ("anons.uz", "ANONS"), ("caexuzbekistan.com", "CAEx Calendar"),
            ("caex-barakafriday.com", "CAEx Baraka Friday"), ("www.uzexpocentre.uz", "Uzexpocentre"),
        ]);
    }

    [Fact]
    public async Task EnsureAsync_ShouldApplyRequestedModelProcessingAndOtherwiseKeepIt()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var delivery = new FakeDeliveryBroker(new FakePostBroker(registry, SystemUtcClock.Instance), registry, SystemUtcClock.Instance, [new OcharoFashionFilter()]);
        var provisioner = await SyncedSources.OcharoAsync(registry, delivery, registered: EverySource.Ocharo, publisherIds: ["afisha"]);

        OcharoSetup manual = (await provisioner.EnsureAsync(contentPublisherIds: ["afisha"], modelProcessing: ModelProcessingModeType.Manual)).ValueOrThrow();

        (await registry.GetAllContentSourcesAsync()).ValueOrThrow().Should().ContainSingle().Which.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);

        (await provisioner.EnsureAsync(contentPublisherIds: ["afisha"], modelProcessing: ModelProcessingModeType.Auto)).ValueOrThrow().Should().BeEquivalentTo(manual);
        (await registry.GetAllContentSourcesAsync()).ValueOrThrow().Single().ModelProcessingModeType.Should().Be(ModelProcessingModeType.Auto);

        (await provisioner.EnsureAsync(enableSchedules: true, contentPublisherIds: ["afisha"])).ValueOrThrow().Should().BeEquivalentTo(manual);
        (await registry.GetAllContentSourcesAsync()).ValueOrThrow().Single().ModelProcessingModeType.Should().Be(ModelProcessingModeType.Auto);

        (await provisioner.EnsureAsync(contentPublisherIds: ["afisha"], modelProcessing: ModelProcessingModeType.Off)).ValueOrThrow().Should().BeEquivalentTo(manual);
        (await registry.GetAllContentSourcesAsync()).ValueOrThrow().Single().ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
    }

    private static PostEnvelope Envelope(string title, string text) => new()
    {
        Type = PostType.Event, Title = title, Text = text,
        Extraction = new() { NormVersion = "test@1", RulesVersion = "test@1" },
    };
}
