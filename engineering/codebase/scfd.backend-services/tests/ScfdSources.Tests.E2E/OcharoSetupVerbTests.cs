using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Scfd.Api.Configurations;
using Scfd.Api.Ocharo;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Meta;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace ScfdSources.Tests.E2E;

public sealed class OcharoSetupVerbTests
{
    [Fact]
    public async Task Setup_ShouldProvisionTheTenantAndSubscriptionsAndPrintTheirIdsLast()
    {
        await using var host = await StartAsync();

        var first = await Run(host.Services, ["setup", "--publisher", "afisha", "--run"]);
        var again = await Run(host.Services, ["setup", "--publisher", "afisha"]);

        first.Exit.Should().Be(0, first.Error);
        var result = JsonDocument.Parse(first.Output.TrimEnd().Split('\n')[^1]).RootElement;
        var subscriptions = result.GetProperty("subscriptions").EnumerateArray().ToArray();
        subscriptions.Should().NotBeEmpty().And.OnlyContain(item => item.GetProperty("contentPublisherId").GetString() == "afisha");
        result.GetProperty("runs").GetArrayLength().Should().Be(subscriptions.Length, "--run queues one capture per pipeline");
        again.Exit.Should().Be(0, again.Error);
        var repeated = JsonDocument.Parse(again.Output.TrimEnd().Split('\n')[^1]).RootElement;
        repeated.GetProperty("tenantId").GetGuid().Should().Be(result.GetProperty("tenantId").GetGuid());
        repeated.GetProperty("subscriptions").EnumerateArray().Select(item => item.GetProperty("subscriptionId").GetGuid())
            .Should().BeEquivalentTo(subscriptions.Select(item => item.GetProperty("subscriptionId").GetGuid()));
        repeated.GetProperty("runs").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Setup_ShouldKeepSchedulesOff_WhenInstagramCaptureIsQueued()
    {
        await using var host = await StartAsync();

        (await Run(host.Services, ["setup", "--publisher", "teplo"])).Exit.Should().Be(1);

        var first = await Run(host.Services, ["setup", "--publisher", "teplo", "--instagram", "--schedules", "--run"]);
        var again = await Run(host.Services, ["setup", "--publisher", "teplo", "--instagram", "--schedules"]);

        first.Exit.Should().Be(0, first.Error);
        again.Exit.Should().Be(0, again.Error);
        using var firstJson = JsonDocument.Parse(first.Output.TrimEnd().Split('\n')[^1]);
        using var againJson = JsonDocument.Parse(again.Output.TrimEnd().Split('\n')[^1]);
        var subscriptions = firstJson.RootElement.GetProperty("subscriptions").EnumerateArray().ToArray();
        subscriptions.Should().HaveCount(3).And.OnlyContain(item => item.GetProperty("contentPublisherId").GetString() == "teplo");
        firstJson.RootElement.GetProperty("runs").GetArrayLength().Should().Be(3);
        againJson.RootElement.GetProperty("runs").GetArrayLength().Should().Be(0);
        againJson.RootElement.GetProperty("subscriptions").EnumerateArray().Select(item => item.GetProperty("pipelineId").GetGuid())
            .Should().BeEquivalentTo(subscriptions.Select(item => item.GetProperty("pipelineId").GetGuid()));
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        foreach (JsonElement subscription in subscriptions)
        {
            var pipeline = Assert.IsType<Result<PipelineModel>.Success>(
                await registry.GetPipelineAsync(subscription.GetProperty("pipelineId").GetGuid())).Value;

            pipeline.Schedules.Should().OnlyContain(schedule => !schedule.IsEnabled);
            pipeline.Schedules.Should().ContainSingle().Which.Should().Match<ScheduleModel>(schedule => schedule.Type == WorkType.Capture
                && schedule.ModeType == ScheduleModeType.Cron && schedule.Cron == "0 1,7,13,19 * * *" && schedule.TimeZone == "Asia/Tashkent");
        }
    }

    [Fact]
    public async Task Setup_ShouldSwitchSchedules_WhenInstagramGoesFromHourlyToManual()
    {
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using (var deployed = await StartAsync(database, [], null))
        {
            var original = await Run(deployed.Services, ["setup", "--publisher", "afisha", "--schedules", "--selector"]);

            original.Exit.Should().Be(0, original.Error);
        }

        await using var host = await StartAsync(database, EverySource.OcharoSpecsOf("afisha", "art_time"), null);
        var hourly = await Run(host.Services,
            ["setup", "--publisher", "afisha", "--publisher", "art_time", "--instagram-hourly", "--selector"]);

        hourly.Exit.Should().Be(0, hourly.Error);
        using var json = JsonDocument.Parse(hourly.Output.TrimEnd().Split('\n')[^1]);
        var registered = json.RootElement.GetProperty("subscriptions").EnumerateArray().ToArray();
        registered.Should().HaveCount(2);
        json.RootElement.GetProperty("selectorVersion").GetInt32().Should().Be(2);

        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        Guid pipelineId = registered.Single(row => row.GetProperty("contentPublisherId").GetString() == "art_time").GetProperty("pipelineId").GetGuid();
        var pipeline = Assert.IsType<Result<PipelineModel>.Success>(await registry.GetPipelineAsync(pipelineId)).Value;

        pipeline.Limits.MaxItems.Should().Be(50);
        pipeline.Schedules.Should().ContainSingle().Which.Should().Match<ScheduleModel>(schedule =>
            schedule.Type == WorkType.Capture && schedule.IsEnabled && schedule.Cron == "3 * * * *" && schedule.TimeZone == "Asia/Tashkent");

        var manual = await Run(host.Services,
            ["setup", "--publisher", "art_time", "--instagram-manual"]);

        manual.Exit.Should().Be(0, manual.Error);
        Assert.IsType<Result<PipelineModel>.Success>(await registry.GetPipelineAsync(pipelineId)).Value.Schedules
            .Should().OnlyContain(schedule => !schedule.IsEnabled);

        var contentSourceRows = Assert.IsType<Result<IReadOnlyList<ContentSourceModel>>.Success>(
            await registry.GetAllContentSourcesAsync()).Value;

        contentSourceRows.Should().OnlyContain(source => source.ModelProcessingModeType == ModelProcessingModeType.Off,
            "setup takes no model option, so each source keeps the declared mode");
    }

    [Fact]
    public async Task Setup_ShouldRejectBeforeResolvingServices_WhenInstagramIsCombinedWithRefresh()
    {
        await using var services = new ServiceCollection().BuildServiceProvider();

        var result = await Run(services, ["setup", "--instagram", "--run", "--refresh"]);

        result.Exit.Should().Be(2);
        result.Error.Should().Contain("--instagram cannot be combined with --refresh");
        result.Output.Should().BeEmpty();
    }

    [Fact]
    public async Task Setup_ShouldQueueOneRefreshRunPerPipeline_WhenRefreshIsAsked()
    {
        await using var host = await StartAsync();

        var refreshed = await Run(host.Services, ["setup", "--publisher", "afisha", "--refresh", "--refresh"]);

        refreshed.Exit.Should().Be(0, refreshed.Error);
        var result = JsonDocument.Parse(refreshed.Output.TrimEnd().Split('\n')[^1]).RootElement;
        var runs = result.GetProperty("runs").EnumerateArray().ToArray();
        runs.Should().HaveCount(result.GetProperty("subscriptions").GetArrayLength())
            .And.OnlyContain(item => item.GetProperty("type").GetString() == "refresh");
    }

    [Fact]
    public async Task Status_ShouldReadEachChannelsCadenceInOneShortLineAndWriteNothing()
    {
        await using var host = await StartAsync();

        var missing = await Run(host.Services, ["status", "--publisher", "afisha"]);
        await Run(host.Services, ["setup", "--publisher", "afisha", "--schedules", "--selector"]);
        await ReadFirstAsync(host.Services);
        var status = await Run(host.Services, ["status", "--publisher", "afisha"]);
        var again = await Run(host.Services, ["status", "--publisher", "afisha"]);

        missing.Exit.Should().Be(1);
        status.Exit.Should().Be(0, status.Error);
        string last = status.Output.TrimEnd().Split('\n')[^1];
        last.Length.Should().BeLessThan(500);
        var result = JsonDocument.Parse(last).RootElement;
        result.GetProperty("tenant").GetString().Should().Be("ocharo");
        var lines = result.GetProperty("pipelines").EnumerateArray().Select(item => item.GetString()!).ToArray();
        lines.Should().Contain("afisha/instagram none");
        lines.Where(line => line != "afisha/instagram none").Should().NotBeEmpty().And.OnlyContain(line => line.StartsWith("afisha/") && line.Contains("capture cron due ")
            && line.Contains("check 1d due "));
        result.GetProperty("subscriptions").EnumerateArray().Select(item => item.GetString()!).Should().HaveCount(3)
            .And.ContainSingle(line => line == "ocharo-events 0 waiting, never read")
            .And.ContainSingle(line => line.StartsWith("afisha/") && line.Contains(" 0 waiting, read 20"));
        again.Output.Should().Be(status.Output, "status reads and never queues or writes");
        (await Run(host.Services, ["status", "--force"])).Exit.Should().Be(2);
    }

    /// <summary>Pulls the tenant's oldest subscription as its subscriber does.</summary>
    private static async Task ReadFirstAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        (await delivery.PullAsync((await delivery.GetAllSubscriptionsAsync()).ValueOrThrow()[0].Id)).ValueOrThrow();
    }

    [Fact]
    public async Task Setup_ShouldAddTheCronCaptureAndDailyCheck_WhenAPipelineHasNoSchedules()
    {
        await using var host = await StartAsync();

        var setup = await Run(host.Services, ["setup", "--publisher", "afisha", "--schedules"]);

        setup.Exit.Should().Be(0, setup.Error);
        using var result = JsonDocument.Parse(setup.Output.TrimEnd().Split('\n')[^1]);
        var pipelineIds = result.RootElement.GetProperty("subscriptions").EnumerateArray()
            .Select(item => item.GetProperty("pipelineId").GetGuid()).ToArray();
        pipelineIds.Should().NotBeEmpty();
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        foreach (Guid id in pipelineIds)
        {
            var pipeline = Assert.IsType<Result<PipelineModel>.Success>(await registry.GetPipelineAsync(id)).Value;
            var capture = pipeline.Schedules.Single(row => row.Type == WorkType.Capture);
            (capture.ModeType, capture.Cron, capture.Every, capture.TimeZone, capture.IsEnabled)
                .Should().Be((ScheduleModeType.Cron, "0 1,7,13,19 * * *", (TimeSpan?)null, "Asia/Tashkent", true));
            var check = pipeline.Schedules.Single(row => row.Type == WorkType.Check);
            (check.ModeType, check.Every, check.IsEnabled).Should().Be((ScheduleModeType.Interval, (TimeSpan?)TimeSpan.FromHours(24), true));
        }
    }

    [Fact]
    public async Task Setup_ShouldKeepTunedStagesAndCaptureOff_WhenRunWithSchedules()
    {
        await using var host = await StartAsync();
        var initial = await Run(host.Services, ["setup", "--publisher", "afisha"]);

        initial.Exit.Should().Be(0, initial.Error);
        using var result = JsonDocument.Parse(initial.Output.TrimEnd().Split('\n')[^1]);
        Guid pipelineId = result.RootElement.GetProperty("subscriptions")[0].GetProperty("pipelineId").GetGuid();
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var original = Assert.IsType<Result<PipelineModel>.Success>(await registry.GetPipelineAsync(pipelineId)).Value;

        Assert.IsType<Result<PipelineModel>.Success>(await registry.UpdatePipelineAsync(pipelineId, new()
        {
            Name = original.Name,
            Scope = original.Scope,
            Schedules =
            [
                new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(12), IsEnabled = false },
                new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(30), Stage = new() { BatchSize = 17 } },
            ],
        }));

        var setup = await Run(host.Services, ["setup", "--publisher", "afisha", "--schedules"]);

        setup.Exit.Should().Be(0, setup.Error);

        var again = await Run(host.Services, ["setup", "--publisher", "afisha", "--schedules"]);

        again.Exit.Should().Be(0, again.Error);

        var saved = Assert.IsType<Result<PipelineModel>.Success>(await registry.GetPipelineAsync(pipelineId)).Value;
        var capture = saved.Schedules.Single(row => row.Type == WorkType.Capture);
        capture.IsEnabled.Should().BeFalse();
        capture.Every.Should().Be(TimeSpan.FromHours(12));
        var postFollowUpCapture = saved.Schedules.Single(row => row.Type == WorkType.PostFollowUpCapture);
        postFollowUpCapture.IsEnabled.Should().BeTrue();
        postFollowUpCapture.Every.Should().Be(TimeSpan.FromMinutes(30));
        postFollowUpCapture.Stage!.BatchSize.Should().Be(17);
        saved.Schedules.Single(row => row.Type == WorkType.Check).IsEnabled.Should().BeTrue();
    }

    [Fact]
    public async Task Setup_ShouldGiveItsOwnSubscriptions_WhenAnotherTenantIsNamed()
    {
        await using var host = await StartAsync();

        var ocharo = await Run(host.Services, ["setup", "--publisher", "afisha"]);
        var probe = await Run(host.Services, ["setup", "--publisher", "afisha", "--tenant", "isolation-check"]);

        probe.Exit.Should().Be(0, probe.Error);
        var owner = JsonDocument.Parse(ocharo.Output.TrimEnd().Split('\n')[^1]).RootElement;
        var other = JsonDocument.Parse(probe.Output.TrimEnd().Split('\n')[^1]).RootElement;
        other.GetProperty("tenantId").GetGuid().Should().NotBe(owner.GetProperty("tenantId").GetGuid());
        other.GetProperty("subscriptions").EnumerateArray().Select(item => item.GetProperty("subscriptionId").GetGuid())
            .Should().NotIntersectWith(owner.GetProperty("subscriptions").EnumerateArray().Select(item => item.GetProperty("subscriptionId").GetGuid()));
        (await Run(host.Services, ["setup", "--tenant", "Not A Slug"])).Exit.Should().Be(1);
    }

    [Fact]
    public async Task Setup_ShouldKeepSourcesClosed_WhenRegisteringAndRepeating()
    {
        await using var host = await StartAsync();

        (await Run(host.Services, ["setup", "--publisher", "afisha"])).Exit.Should().Be(0);
        (await ModesAsync(host)).Should().NotBeEmpty().And.OnlyContain(mode => mode == ModelProcessingModeType.Off);

        var again = await Run(host.Services, ["setup", "--publisher", "afisha", "--schedules"]);

        again.Exit.Should().Be(0, again.Error);
        (await ModesAsync(host)).Should().OnlyContain(mode => mode == ModelProcessingModeType.Off);
    }

    /// <summary>Holds the publishers <c>ocharo-selector.json</c> lists; the default setup lacks CAEx's calendar.</summary>
    private static readonly string[] SelectorPublishers = ["afisha", "anons", "caex", "uzexpocentre"];

    [Fact]
    public async Task Setup_ShouldSayWhatItLeftAlone_WhenAnOperatorArchivedTheSubscriptions()
    {
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using var host = await StartAsync(database, EverySource.OcharoSpecsOf(SelectorPublishers), null);
        var first = Last((await Run(host.Services, SelectorSetup())).Output);
        first.GetProperty("selectorStatus").GetString().Should().Be("active");
        Guid selector = first.GetProperty("selectorSubscriptionId").GetGuid();
        Guid[] filtered = [.. first.GetProperty("subscriptions").EnumerateArray().Select(item => item.GetProperty("subscriptionId").GetGuid())];
        using (var scope = host.Services.CreateScope())
            foreach (var id in filtered.Append(selector))
                Assert.IsType<Result<SubscriptionModel>.Success>(
                    await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().SetStateAsync(id, SubscriptionStatus.Archived));

        var again = await Run(host.Services, [.. SelectorSetup(), "--selector-reset"]);

        again.Exit.Should().Be(0, again.Error);
        again.Error.Should().Contain($"subscription {selector}, version 1 (archived by an operator, left as it is)");
        var left = Last(again.Output);
        (left.GetProperty("selectorSubscriptionId").GetGuid(), left.GetProperty("selectorStatus").GetString()).Should().Be((selector, "archived"));
        left.GetProperty("subscriptions").EnumerateArray()
            .Select(item => (item.GetProperty("subscriptionId").GetGuid(), item.GetProperty("subscriptionStatus").GetString()))
            .Should().Equal(filtered.Select(id => (id, (string?)"archived")));
    }

    [Fact]
    public async Task Setup_WithSelector_ShouldCreateOneSubscription_AndReuseIt()
    {
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using var host = await StartAsync(database, EverySource.OcharoSpecsOf(SelectorPublishers), null);

        var first = await Run(host.Services, SelectorSetup());
        var again = await Run(host.Services, SelectorSetup());

        first.Exit.Should().Be(0, first.Error);
        again.Exit.Should().Be(0, again.Error);
        var created = Last(first.Output);
        var reused = Last(again.Output);
        created.GetProperty("selectorVersion").GetInt32().Should().Be(1);
        reused.GetProperty("selectorSubscriptionId").GetGuid().Should().Be(created.GetProperty("selectorSubscriptionId").GetGuid());
        reused.GetProperty("selectorVersion").GetInt32().Should().Be(1);
        first.Error.Should().Contain("selector ocharo-events: subscription " + created.GetProperty("selectorSubscriptionId").GetGuid());

        var stored = Assert.Single(await SelectorSubscriptionsAsync(host));

        stored.Id.Should().Be(created.GetProperty("selectorSubscriptionId").GetGuid());
        stored.Name.Should().Be("ocharo-events");
        stored.Schema.Should().Be("wod.event.v1");
        stored.Status.Should().Be(SubscriptionStatus.Active);
        stored.BackfillModeType.Should().Be(BackfillModeType.Live);
        stored.PipelineId.Should().BeNull();
        stored.FilterKey.Should().BeNull();
        stored.SelectorVersion.Should().Be(1);
        stored.Context.Should().Equal(new Dictionary<string, string> { ["catalog"] = "ocharo-fashion" });
        stored.Selector!.SubjectTypes.Should().Equal(SubjectType.Event);
        stored.Selector.ExcludeTimeframes.Should().Equal(PostTimeframeType.Past);
        var include = stored.Selector.ContentSources.Include;
        include.Select(reference => reference.Context["contentPublisher"]).Should().Equal(SelectorPublishers);
        include.Single(reference => reference.Context["contentPublisher"] == "caex").Context["defaultKind"].Should().Be("exhibition");
        (await PublisherNamesAsync(host, include.Select(reference => reference.ContentPublisherId!.Value))).Should()
            .Equal("Afisha Uzbekistan", "ANONS Uzbekistan", "CAEx Uzbekistan", "Uzexpocentre");
        reused.GetProperty("subscriptions").GetArrayLength().Should().BePositive("the per-pipeline filter subscriptions keep being created");
    }

    [Fact]
    public async Task Setup_WithoutSelector_ShouldCreateNoSelectorSubscription_AndPrintNoSelectorFields()
    {
        await using var host = await StartAsync();

        var setup = await Run(host.Services, ["setup", "--publisher", "afisha"]);

        setup.Exit.Should().Be(0, setup.Error);
        Last(setup.Output).TryGetProperty("selectorSubscriptionId", out _).Should().BeFalse();
        Last(setup.Output).TryGetProperty("selectorVersion", out _).Should().BeFalse();
        (await SelectorSubscriptionsAsync(host)).Should().BeEmpty();
    }

    [Fact]
    public async Task Setup_WithSelectorReset_ShouldKeepTheVersion_WhenTheFileIsUnchanged()
    {
        await using var host = await StartAsync();

        (await Run(host.Services, SelectorSetup())).Exit.Should().Be(0);

        var reset = await Run(host.Services, [.. SelectorSetup(), "--selector-reset"]);

        reset.Exit.Should().Be(0, reset.Error);
        Last(reset.Output).GetProperty("selectorVersion").GetInt32().Should().Be(1, "a selector equal to the stored one writes nothing");
        (await SelectorSubscriptionsAsync(host)).Should().ContainSingle().Which.SelectorVersion.Should().Be(1);
    }

    [Fact]
    public async Task Setup_WithSelector_ShouldKeepAClientsEdit_AndOnlyAResetPutsTheFileBack()
    {
        await using var host = await StartAsync();
        var created = Last((await Run(host.Services, SelectorSetup())).Output);
        var id = created.GetProperty("selectorSubscriptionId").GetGuid();
        using (var scope = host.Services.CreateScope())
        {
            var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
            var edited = Assert.IsType<Result<SelectorUpdateModel>.Success>(await delivery.SetSelectorAsync(id, new()
            {
                Selector = (await SelectorSubscriptionsAsync(host)).Single().Selector! with { ExcludeTopics = ["marathon"] },
                UpdatedBy = "a client",
            })).Value;

            edited.Subscription.SelectorVersion.Should().Be(2);
        }

        var kept = Last((await Run(host.Services, SelectorSetup())).Output);

        kept.GetProperty("selectorVersion").GetInt32().Should().Be(2);
        (await SelectorSubscriptionsAsync(host)).Single().Selector!.ExcludeTopics.Should().Equal("marathon");

        var reset = await Run(host.Services, [.. SelectorSetup(), "--selector-reset"]);

        reset.Exit.Should().Be(0, reset.Error);
        Last(reset.Output).GetProperty("selectorVersion").GetInt32().Should().Be(3);
        Last(reset.Output).GetProperty("selectorSubscriptionId").GetGuid().Should().Be(id);
        (await SelectorSubscriptionsAsync(host)).Single().Selector!.ExcludeTopics.Should().BeEmpty();
    }

    [Fact]
    public async Task Setup_WithSelector_ShouldBindEachLoadedPublisher_AndSkipTheOnesTheFileListsButNoPackageLoads()
    {
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using var deployed = await StartAsync(database, [], null);

        var first = await Run(deployed.Services, ["setup", "--publisher", "afisha", "--selector"]);

        first.Exit.Should().Be(0, first.Error);
        Last(first.Output).GetProperty("selectorVersion").GetInt32().Should().Be(1);

        var stored = Assert.Single(await SelectorSubscriptionsAsync(deployed));

        stored.Selector!.ContentSources.Include.Select(reference => reference.Context["contentPublisher"]).Should().Equal("afisha");

        await using var grown = await StartAsync(database, EverySource.OcharoSpecsOf("anons", "caex"), null);
        var more = await Run(grown.Services, ["setup", "--publisher", "caex", "--publisher", "anons", "--selector", "--selector-reset"]);

        more.Exit.Should().Be(0, more.Error);
        Last(more.Output).GetProperty("selectorVersion").GetInt32().Should().Be(2);

        var include = Assert.Single(await SelectorSubscriptionsAsync(grown)).Selector!.ContentSources.Include;

        include.Select(reference => reference.Context["contentPublisher"]).Should().Equal("afisha", "anons", "caex");
        include.Single(reference => reference.Context["contentPublisher"] == "caex").Context["defaultKind"].Should().Be("exhibition");
    }

    private static string[] SelectorSetup() => ["setup", .. SelectorPublishers.SelectMany(publisher => new[] { "--publisher", publisher }), "--selector"];

    private static JsonElement Last(string output) => JsonDocument.Parse(output.TrimEnd().Split('\n')[^1]).RootElement;

    private static async Task<List<SubscriptionModel>> SelectorSubscriptionsAsync(WebApplication host)
    {
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var tenant = Assert.IsType<Result<IReadOnlyList<TenantModel>>.Success>(await registry.GetAllTenantsAsync()).Value.Single(item => item.Slug == "ocharo");
        var subscriptions = Assert.IsType<Result<IReadOnlyList<SubscriptionModel>>.Success>(
            await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().GetAllSubscriptionsAsync(tenant.Id)).Value;

        return [.. subscriptions.Where(subscription => subscription.Type == SubscriptionType.Selector)];
    }

    private static async Task<string[]> PublisherNamesAsync(WebApplication host, IEnumerable<Guid> ids)
    {
        using var scope = host.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var tenant = Assert.IsType<Result<IReadOnlyList<TenantModel>>.Success>(await registry.GetAllTenantsAsync()).Value.Single(item => item.Slug == "ocharo");
        var publishers = Assert.IsType<Result<IReadOnlyList<ContentPublisherDto>>.Success>(await registry.GetAllContentPublishersAsync()).Value;

        return [.. ids.Select(id => publishers.Single(publisher => publisher.Id == id).Name)];
    }

    private static async Task<List<ModelProcessingModeType>> ModesAsync(WebApplication host)
    {
        using var scope = host.Services.CreateScope();

        return (await ContentSourcesAsync(scope.ServiceProvider.GetRequiredService<IRegistrationBroker>())).Select(source => source.ModelProcessingModeType).ToList();
    }

    private static async Task<List<ContentSourceModel>> ContentSourcesAsync(IRegistrationBroker registry)
    {
        var tenants = Assert.IsType<Result<IReadOnlyList<TenantModel>>.Success>(await registry.GetAllTenantsAsync()).Value;
        var sources = new List<ContentSourceModel>();
                    sources.AddRange(Assert.IsType<Result<IReadOnlyList<ContentSourceModel>>.Success>(await registry.GetAllContentSourcesAsync()).Value);

        return sources;
    }

    [Theory]
    [InlineData("ocharo")]
    [InlineData("ocharo setup --publisher")]
    [InlineData("ocharo setup --force")]
    [InlineData("ocharo setup --selector-reset")]
    public async Task Setup_ShouldAnswerItsUsageWithoutServing_WhenArgumentsAreInvalid(string commandLine)
    {
        string[] args = commandLine.Split(' ');
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await ServiceHost.RunAsync(args,
            builder =>
            {
                builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DB_CONNECTION"] = "Host=127.0.0.1;Port=1;Database=unreachable;Username=synthetic;Timeout=1",
                });
                builder.Configure();
                builder.Services.AddFakeFiles();
                builder.Services.AddEveryRegisteredSource(builder.Configuration);
            },
            _ => throw new InvalidOperationException("A verb must not start the source host."),
            verbs => verbs.AddHostVerb(OcharoSetupVerb.Name, (services, verb, ct) =>
                OcharoSetupVerb.RunAsync(services, verb.Arguments, verb.Output, verb.Error, ct)),
            output, error, CancellationToken.None);

        exit.Should().Be(2, error.ToString());
        error.ToString().Should().Contain("Usage: ocharo setup");
        output.ToString().Should().BeEmpty();
    }

    /// <summary>Starts a host over a database of its own, which goes when the host does.</summary>
    private static async Task<WebApplication> StartAsync()
    {
        var database = await ContentSourcePostgres.NewDatabaseAsync();

        return await StartAsync(database, EverySource.OcharoSpecs, database);
    }

    /// <summary>Starts a host over a database that loads the deployed packages and those of the given sources.</summary>
    private static async Task<WebApplication> StartAsync(
        string database,
        IEnumerable<ContentSourceSpec> packages,
        TestDatabase? owned)
    {
        var builder = TestHostBuilder.Compose(new() { ["DatabaseSettings:ConnectionString"] = database });
        builder.Services.AddEveryRegisteredSourceWithoutPackages(builder.Configuration).AddSourcePackages(packages);
        var host = builder.BuildOwning(owned);
        await host.ConfigureAsync();

        return host;
    }

    private static Task<(int Exit, string Output, string Error)> Run(IServiceProvider services, string[] arguments) =>
        VerbOutput.CaptureAsync((output, error) => OcharoSetupVerb.RunAsync(services, arguments, output, error, CancellationToken.None));
}
