using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Scfd.Tests.Shared;
using ScfdAdapters.Tests.Integration.Marketplace;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>Setup of a planned source subscribes and switches; the plan alone sets how it is collected.</summary>
[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class PlannedSetupTests
{
    [Fact]
    public async Task Setup_ShouldLeaveEqualPlans_WhenHavenAndListingsRunInOppositeOrders()
    {
        await using TestDatabase havenFirst = await SetupHost.NewDatabaseAsync(), listingsFirst = await SetupHost.NewDatabaseAsync();
        foreach (var (connectionString, profiles) in new (string, MarketplaceProfile[])[]
        {
            (havenFirst, [MarketplaceProfiles.Haven, MarketplaceProfiles.Listings]),
            (listingsFirst, [MarketplaceProfiles.Listings, MarketplaceProfiles.Haven]),
        })
        {
            await using var host = await StartAsync(connectionString);
            foreach (var profile in profiles)
                await SetupAsync(host, profile, schedules: true);

            var pipelines = await PipelinesAsync(host);
            pipelines.Should().HaveCount(7).And.OnlyContain(row => row.Limits == OlxPipelinePlan.Declaration.Targets[0].Limits
                && row.Schedules.All(schedule => schedule.IsEnabled));
            var subscriptions = await host.ValueAsync<IDeliveryBroker, IReadOnlyList<SubscriptionModel>>(delivery => delivery.ListSubscriptionsAsync());
            var rent = pipelines.Where(row => row.TargetKey is OlxPipelinePlan.ApartmentsRent or OlxPipelinePlan.HousesRent or OlxPipelinePlan.DailyRent).Select(row => row.Id);
            subscriptions.GroupBy(row => row.TenantId).Select(tenant => tenant.Select(row => row.PipelineId!.Value).ToHashSet())
                .Should().HaveCount(2).And.OnlyContain(tenant => tenant.IsSupersetOf(rent), "both products share the three rent searches");
        }

        var plans = await PipelinePlanSnapshot.PlansAsync(havenFirst);
        plans.Should().Contain("apartments_rent").And.NotContain("Haven").And.NotContain("Listings");
        (await PipelinePlanSnapshot.PlansAsync(listingsFirst)).Should().Be(plans);
    }

    [Fact]
    public async Task Setup_ShouldDeliverTheSameEvents_WhenHavenAndListingsRunInOppositeOrders()
    {
        var delivered = new List<string[]>();
        foreach (var profiles in new[] { new[] { MarketplaceProfiles.Haven, MarketplaceProfiles.Listings }, [MarketplaceProfiles.Listings, MarketplaceProfiles.Haven] })
        {
            var clock = SetupHost.NewClock();
            var origin = new FakeOrigin(clock);
            await using var host = await SetupHost.StartAsync(await SetupHost.NewDatabaseAsync(), clock, services =>
            {
                Compose(services);
                services.AddSingleton<IPageFetcher>(origin);
            });
            foreach (var profile in profiles)
                await SetupAsync(host, profile, schedules: true);
            foreach (var target in OlxPipelinePlan.Declaration.Targets)
                origin.Serve(target.Url, OlxSection.Grid());

            // Each round shows a section one new or repriced ad, since a run reads the ads of one page in no set order.
            foreach (var (listing, id, price) in new[]
            {
                (OlxSourceAdapter.ApartmentRentCatalog, "Aa001", "700 USD"), (OlxSourceAdapter.ApartmentSaleCatalog, "Bb002", "90000 USD"),
                (OlxSourceAdapter.ApartmentRentCatalog, "Aa001", "650 USD"), (OlxSourceAdapter.HouseRentCatalog, "Cc003", "900 USD"),
                (OlxSourceAdapter.ApartmentRentCatalog, "Dd004", "500 USD"),
            })
            {
                origin.Serve(listing, OlxSection.Grid(OlxSection.AdUrl(id)));
                origin.Serve(OlxSection.AdUrl(id), OlxSection.Ad(id, price, "Chilanzar"));
                (await host.TickAsync()).Should().BePositive();
                await host.DrainAsync();
                clock.Advance(TimeSpan.FromHours(2));
            }

            delivered.Add(await EventLinesAsync(host));
        }

        delivered[0].Should().Equal(
            "haven apartments_rent: PostNew Aa001 700, PostChanged Aa001 650, PostNew Dd004 500",
            "haven daily_rent: ",
            "haven houses_rent: PostNew Cc003 900",
            "listings apartments_rent: PostNew Aa001 700, PostChanged Aa001 650, PostNew Dd004 500",
            "listings apartments_sale: PostNew Bb002 90000",
            "listings commercial_rent: ",
            "listings commercial_sale: ",
            "listings daily_rent: ",
            "listings houses_rent: PostNew Cc003 900",
            "listings houses_sale: ");
        delivered[1].Should().Equal(delivered[0]);
    }

    [Fact]
    public async Task Setup_ShouldWriteNoPipelineValue_WhenItRuns()
    {
        const string values = """
            SELECT string_agg(line, E'\n' ORDER BY line) FROM (
                SELECT (to_jsonb(p) - 'failures_since')::text AS line FROM scfd.pipelines p
                UNION ALL SELECT (to_jsonb(s) - 'is_enabled' - 'next_due_at')::text FROM scfd.schedules s) AS stored
            """;
        await using var host = await StartAsync();
        var rows = await PipelinePlanSnapshot.RowsAsync(host.ConnectionString);
        var stored = await host.ScalarAsync<string>(values);
        host.Clock.Advance(TimeSpan.FromHours(6));

        await SetupAsync(host, MarketplaceProfiles.Haven, schedules: false);
        await OcharoAsync(host, schedules: false);

        (await PipelinePlanSnapshot.RowsAsync(host.ConnectionString)).Should().Be(rows, "without the switch setup writes no pipeline or schedule");

        await SetupAsync(host, MarketplaceProfiles.Haven, schedules: true);
        await OcharoAsync(host, schedules: true);

        (await host.ScalarAsync<string>(values)).Should().Be(stored, "the switch is all setup writes");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.schedules WHERE is_enabled")).Should().Be(10, "three searches and two sections, a capture and a check each");
    }

    [Fact]
    public async Task Setup_ShouldKeepEveryId_WhenItRunsTwice()
    {
        const string ids = """
            SELECT string_agg(line, E'\n' ORDER BY line) FROM (
                SELECT 'pipeline ' || id AS line FROM scfd.pipelines UNION ALL SELECT 'schedule ' || id FROM scfd.schedules
                UNION ALL SELECT 'subscription ' || id FROM scfd.subscriptions) AS stored
            """;
        await using var host = await StartAsync();
        var haven = await SetupAsync(host, MarketplaceProfiles.Haven, schedules: true);
        var listings = await SetupAsync(host, MarketplaceProfiles.Listings, schedules: true);
        var ocharo = await OcharoAsync(host, schedules: true);
        var stored = await host.ScalarAsync<string>(ids);
        host.Clock.Advance(TimeSpan.FromHours(6));

        (await SetupAsync(host, MarketplaceProfiles.Listings, schedules: true)).Should().BeEquivalentTo(listings);
        (await SetupAsync(host, MarketplaceProfiles.Haven, schedules: true)).Should().BeEquivalentTo(haven);
        (await OcharoAsync(host, schedules: true)).Should().BeEquivalentTo(ocharo);

        (await host.ScalarAsync<string>(ids)).Should().Be(stored);
    }

    [Fact]
    public async Task Setup_ShouldAnswerConflictAndChangeNoRow_WhenTheTargetIsNotPlannedOnThisHost()
    {
        await using var host = await SetupHost.StartAsync(SetupHost.NewClock(), services =>
        {
            Compose(services);
            services.RemoveAll<PipelinePlanDeclaration>();
        });
        var before = await SchemaSnapshot.TakeAsync(host.ConnectionString);

        var marketplace = await host.RunAsync<MarketplaceProvisioner, Result<MarketplaceSetup>>(setup => setup.EnsureAsync(MarketplaceProfiles.Haven));
        var ocharo = await host.RunAsync<OcharoContentSourceProvisioner, Result<OcharoSetup>>(setup => setup.EnsureAsync());

        foreach (var (error, target) in new[]
        {
            (marketplace.Should().BeOfType<Result<MarketplaceSetup>.Failure>().Subject.Error, "'apartments_rent' of 'olx_uz_website'"),
            (ocharo.Should().BeOfType<Result<OcharoSetup>.Failure>().Subject.Error, "of 'afisha_website'"),
        })
        {
            error.Type.Should().Be(AppErrorType.Conflict);
            error.Message.Should().Contain(target).And.Contain("pipeline plan");
        }
        (await SchemaSnapshot.TakeAsync(host.ConnectionString)).Should().Equal(before, "tenant, pipeline, subscription and catalog included");
    }

    [Fact]
    public async Task OcharoSetup_ShouldGiveTheSamePlan_WhenBootRunsBeforeOrAfterIt()
    {
        await using TestDatabase bootFirst = await SetupHost.NewDatabaseAsync(), setupFirst = await SetupHost.NewDatabaseAsync();
        await using (var host = await StartAsync(bootFirst))
        {
            await host.Provider.ReconcileScfdContentSourceSectionsAsync([.. host.EligibleSourceIds], CancellationToken.None);
            await OcharoAsync(host, schedules: false);
        }
        await using (var host = await StartAsync(setupFirst))
        {
            await OcharoAsync(host, schedules: false);
            await host.Provider.ReconcileScfdContentSourceSectionsAsync([.. host.EligibleSourceIds], CancellationToken.None);
        }

        var plans = await PipelinePlanSnapshot.PlansAsync(bootFirst);

        plans.Split('\n').Where(line => line.StartsWith("afisha_website", StringComparison.Ordinal)).Should().HaveCount(2, "boot creates no pipeline for the concerts section");
        (await PipelinePlanSnapshot.PlansAsync(setupFirst)).Should().Be(plans);
    }

    [Fact]
    public async Task Setup_ShouldKeepTheOperatorsSwitchAndValues_WhenAnotherProductAsksForSchedules()
    {
        await using var host = await StartAsync();
        var haven = await SetupAsync(host, MarketplaceProfiles.Haven, schedules: true);
        haven.Searches.Should().OnlyContain(search => search.SchedulesLeftOff.Count == 0);
        // The operator turns the apartments' capture off before it ever ran, and tunes the pipeline.
        var apartments = await PipelineAsync(host, OlxPipelinePlan.ApartmentsRent);
        await UpdateAsync(host, apartments, new PipelineUpdate
        {
            Name = "Flats", Scope = apartments.Scope, Limits = new() { MaxItems = 10 },
            Schedules =
            [
                new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6), IsEnabled = false },
                new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(24), IsEnabled = true },
            ],
        });
        var rows = await PipelinePlanSnapshot.RowsAsync(host.ConnectionString);
        host.Clock.Advance(TimeSpan.FromHours(6));

        var listings = await SetupAsync(host, MarketplaceProfiles.Listings, schedules: true);

        listings.Searches.Single(search => search.PipelineId == apartments.Id).SchedulesLeftOff.Should().Equal(WorkType.Capture);
        listings.Searches.Where(search => search.PipelineId != apartments.Id).Should().OnlyContain(search => search.SchedulesLeftOff.Count == 0);
        (await PipelinePlanSnapshot.RowsAsync(host.ConnectionString)).Split('\n').Should().Contain(rows.Split('\n').Where(line => line.Contains(apartments.Id.ToString())),
            "the operator's pipeline and both of its schedules stay as stored");
        (await PipelineAsync(host, OlxPipelinePlan.HousesSale)).Schedules.Should().OnlyContain(row => row.IsEnabled, "a schedule nobody turned off starts");

        // Turned on again by hand, the schedule is no longer off by the operator's choice.
        var tuned = await PipelineAsync(host, OlxPipelinePlan.ApartmentsRent);
        await UpdateAsync(host, tuned, new PipelineUpdate
        {
            Name = tuned.Name, Scope = tuned.Scope,
            Schedules = [.. tuned.Schedules.Select(row => new ScheduleDeclaration { Type = row.Type, ModeType = row.ModeType, Every = row.Every, TimeZone = row.TimeZone })],
        });
        (await PipelineAsync(host, OlxPipelinePlan.ApartmentsRent)).Schedules.Should().OnlyContain(row => row.IsEnabled && row.TurnedOffAtUtc == null);
    }

    [Fact]
    public async Task Setup_ShouldLeaveAPlannedScheduleOff_WhenAnOperatorTurnedItOffBeforeItWasEverOn()
    {
        await using var host = await StartAsync();
        var apartments = await PipelineAsync(host, OlxPipelinePlan.ApartmentsRent);
        apartments.Schedules.Should().OnlyContain(row => !row.IsEnabled && row.TurnedOffAtUtc == null, "the plan's rows start off and nobody touched them");
        (await host.RunAsync<IPipelineScheduleService, Result>(schedules =>
            schedules.ChangeAsync(apartments.Id, WorkType.Capture, row => row with { IsEnabled = false }))).Should().BeOfType<Result.Success>();

        var haven = await SetupAsync(host, MarketplaceProfiles.Haven, schedules: true);

        haven.Searches.Single(search => search.PipelineId == apartments.Id).SchedulesLeftOff.Should().Equal(WorkType.Capture);
        (await PipelineAsync(host, OlxPipelinePlan.ApartmentsRent)).Schedules.Select(row => (row.Type, row.IsEnabled)).Should()
            .Equal((WorkType.Capture, false), (WorkType.Check, true));
        (await PipelineAsync(host, OlxPipelinePlan.HousesRent)).Schedules.Should().OnlyContain(row => row.IsEnabled, "a row nobody touched starts");
    }

    [Fact]
    public async Task Setup_ShouldLeaveAnOperationThePlanDroppedOff_WhenAnOperatorHadChangedItsCadence()
    {
        await using var connectionString = await SetupHost.NewDatabaseAsync();
        var clock = SetupHost.NewClock();
        var files = new InMemoryFiles(new FakeFilesOptions(), clock);
        await using (var first = await SetupHost.StartAsync(connectionString, clock, SetupHost.Sharing(files, Compose)))
        {
            // The operator paces the checks of a section nothing turned on yet.
            var apartments = await PipelineAsync(first, OlxPipelinePlan.ApartmentsRent);
            await UpdateAsync(first, apartments, new PipelineUpdate
            {
                Name = apartments.Name, Scope = apartments.Scope,
                Schedules = [.. apartments.Schedules.Select(row => new ScheduleDeclaration
                {
                    Type = row.Type, ModeType = row.ModeType, Every = row.Type == WorkType.Check ? TimeSpan.FromHours(12) : row.Every,
                    TimeZone = row.TimeZone, IsEnabled = false,
                })],
            });
        }
        await using var host = await SetupHost.StartAsync(connectionString, clock, SetupHost.Sharing(files, services =>
        {
            Compose(services);
            services.RemoveAll<PipelinePlanDeclaration>();
            services.AddSingleton(OlxPipelinePlan.Declaration with
            {
                Targets =
                [
                    .. OlxPipelinePlan.Declaration.Targets.Select(target => target.Key != OlxPipelinePlan.ApartmentsRent ? target : target with
                    {
                        Operations = [.. target.Operations.Where(item => item.Type == WorkType.Capture)],
                    }),
                ],
            });
        }));

        var haven = await SetupAsync(host, MarketplaceProfiles.Haven, schedules: true);

        var stored = await PipelineAsync(host, OlxPipelinePlan.ApartmentsRent);
        stored.Schedules.Select(row => (row.Type, row.Every, row.IsEnabled)).Should().Equal(
            (WorkType.Capture, TimeSpan.FromHours(2), true), (WorkType.Check, TimeSpan.FromHours(12), false));
        haven.Searches.Should().OnlyContain(search => search.SchedulesLeftOff.Count == 0, "setup asked for nothing the plan dropped");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Setup_ShouldKeepWhatAnOperatorSaves_WhileItRuns(bool isMarketplace)
    {
        await using var host = await StartAsync(await SetupHost.NewDatabaseAsync());
        var planned = (await host.ValueAsync<IRegistrationBroker, IReadOnlyList<PipelineModel>>(registry => registry.ListPipelinesAsync()))
            .First(row => isMarketplace ? row.TargetKey == OlxPipelinePlan.ApartmentsRent : row.Scope.Url!.Contains("afisha.uz", StringComparison.Ordinal));
        Task SaveAsync(string name, int captureHours, bool isCheckOn) => UpdateAsync(host, planned, new PipelineUpdate
        {
            Name = name, Scope = planned.Scope,
            Schedules =
            [
                new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(captureHours), IsEnabled = false },
                new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(24), IsEnabled = isCheckOn },
            ],
        });
        await SaveAsync("Before", captureHours: 6, isCheckOn: true);

        var leftOff = await RunBesideAsync(host, isMarketplace, () => SaveAsync("Renamed", captureHours: 7, isCheckOn: false));

        var stored = await host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.GetPipelineAsync(planned.Id));
        stored.Name.Should().Be("Renamed");
        stored.Schedules.Select(row => (row.Type, row.Every, row.IsEnabled)).Should().Equal(
            (WorkType.Capture, TimeSpan.FromHours(7), true), (WorkType.Check, TimeSpan.FromHours(24), false));
        leftOff[planned.Id].Should().Equal([WorkType.Check], "setup tells what is stored now");
    }

    [Fact]
    public async Task Setup_ShouldLeaveANewerPlanInForce_WhenItSyncsWhileSetupRuns()
    {
        await using var connectionString = await SetupHost.NewDatabaseAsync();
        var clock = SetupHost.NewClock();
        var files = new InMemoryFiles(new FakeFilesOptions(), clock);
        await using var host = await SetupHost.StartAsync(connectionString, clock, SetupHost.Sharing(files, Compose));

        await RunBesideAsync(host, isMarketplace: true, () => StartChangedAsync("Second name", 3));

        await AssertAsync("Second name", 3);
        await StartChangedAsync("Third name", 4);
        await AssertAsync("Third name", 4);

        async Task StartChangedAsync(string name, int hours)
        {
            await using var next = await SetupHost.StartAsync(connectionString, clock, SetupHost.Sharing(files, services =>
            {
                Compose(services);
                services.RemoveAll<PipelinePlanDeclaration>();
                services.AddSingleton(OlxPipelinePlan.Declaration with
                {
                    Targets =
                    [
                        .. OlxPipelinePlan.Declaration.Targets.Select(target => target.Key != OlxPipelinePlan.ApartmentsRent ? target : target with
                        {
                            Name = name,
                            Operations = [.. target.Operations.Select(item => item.Type == WorkType.Capture ? item with { Every = TimeSpan.FromHours(hours) } : item)],
                        }),
                    ],
                });
            }));
        }

        async Task AssertAsync(string name, int hours)
        {
            var stored = await PipelineAsync(host, OlxPipelinePlan.ApartmentsRent);
            stored.Name.Should().Be(name);
            stored.Schedules.Select(row => (row.Type, row.IsEnabled)).Should().Equal((WorkType.Capture, true), (WorkType.Check, true));
            stored.Schedules[0].Every.Should().Be(TimeSpan.FromHours(hours));
        }
    }

    [Fact]
    public async Task StageSave_ShouldRecordWhenTheOperatorTurnedTheStageOff()
    {
        await using var host = await StartAsync();
        var pipeline = await PipelineAsync(host, OlxPipelinePlan.HousesRent);
        await host.EnableStageAsync(pipeline.Id, WorkType.PostPreviewCapture, TimeSpan.FromMinutes(10));
        (await StageAsync()).TurnedOffAtUtc.Should().BeNull();
        host.Clock.Advance(TimeSpan.FromHours(1));
        var source = await host.ValueAsync<IRegistrationBroker, ContentSourceModel>(registry => registry.GetContentSourceAsync(pipeline.ContentSourceId));
        var off = new ScheduleDeclaration
        {
            Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(10), IsEnabled = false, Stage = new() { BatchSize = 10 },
        };

        await host.ValueAsync<PipelineStages, bool>(stages => stages.SaveAsync(pipeline, source, off, seedOnly: false, CancellationToken.None));

        var turnedOff = host.Clock.GetUtcNow();
        (await StageAsync()).TurnedOffAtUtc.Should().Be(turnedOff);
        host.Clock.Advance(TimeSpan.FromHours(1));
        await host.ValueAsync<PipelineStages, bool>(stages => stages.SaveAsync(pipeline, source, off, seedOnly: false, CancellationToken.None));
        (await StageAsync()).TurnedOffAtUtc.Should().Be(turnedOff, "a second save of an off stage is no second switch");

        async Task<ScheduleModel> StageAsync() =>
            (await PipelineAsync(host, OlxPipelinePlan.HousesRent)).Schedules.Single(row => row.Type == WorkType.PostPreviewCapture);
    }

    [Theory]
    [InlineData(SubscriptionStatus.Suspended)]
    [InlineData(SubscriptionStatus.Archived)]
    public async Task Setup_ShouldKeepTheSubscription_WhenItIsSuspendedOrArchived(SubscriptionStatus status)
    {
        const string rows = "SELECT string_agg(s.xmin::text || row_to_json(s)::text, E'\\n' ORDER BY s.id) FROM scfd.subscriptions s";
        await using var host = await StartAsync();
        var haven = await SetupAsync(host, MarketplaceProfiles.Haven, schedules: false);
        var ocharo = await OcharoAsync(host, schedules: false, selector: true);
        haven.Searches.Should().OnlyContain(search => search.SubscriptionStatus == SubscriptionStatus.Active);
        foreach (var subscription in await host.ValueAsync<IDeliveryBroker, IReadOnlyList<SubscriptionModel>>(delivery => delivery.ListSubscriptionsAsync()))
            await host.ValueAsync<IDeliveryBroker, SubscriptionModel>(delivery => delivery.SetStateAsync(subscription.Id, status));
        var stored = await host.ScalarAsync<string>(rows);
        host.Clock.Advance(TimeSpan.FromHours(6));

        var again = await SetupAsync(host, MarketplaceProfiles.Haven, schedules: false);
        var events = await OcharoAsync(host, schedules: false, selector: true);

        (await host.ScalarAsync<string>(rows)).Should().Be(stored, "setup neither replaces nor revives what an operator closed");
        again.Searches.Select(search => (search.SubscriptionId, search.SubscriptionStatus)).Should().Equal(haven.Searches.Select(search => (search.SubscriptionId, status)));
        events.ContentSources.Select(route => (route.SubscriptionId, route.SubscriptionStatus)).Should().Equal(ocharo.ContentSources.Select(route => (route.SubscriptionId, status)));
        (events.SelectorSubscriptionId, events.SelectorStatus).Should().Be((ocharo.SelectorSubscriptionId, status));
        var read = await host.ValueAsync<MarketplaceProvisioner, MarketplaceStatus>(setup => setup.ReadAsync(MarketplaceProfiles.Haven));
        read.Searches.Where(search => search.Pipeline is not null).Should().HaveCount(3).And.OnlyContain(search => search.SubscriptionStatus == status);
    }

    [Fact]
    public async Task Setup_ShouldKeepTheActiveSubscription_WhenAnEarlierReleaseLeftARetiredOneBesideIt()
    {
        await using var host = await StartAsync();
        var first = (await SetupAsync(host, MarketplaceProfiles.Haven, schedules: false)).Searches[0];
        await host.ValueAsync<IDeliveryBroker, SubscriptionModel>(delivery => delivery.SetStateAsync(first.SubscriptionId, SubscriptionStatus.Archived));
        var model = await host.ValueAsync<IDeliveryBroker, SubscriptionModel>(delivery => delivery.GetSubscriptionAsync(first.SubscriptionId));
        host.Clock.Advance(TimeSpan.FromHours(1));
        var second = await host.ValueAsync<IDeliveryBroker, SubscriptionModel>(delivery => delivery.SubscribeAsync(new()
        {
            TenantId = model.TenantId, PipelineId = model.PipelineId, FilterKey = model.FilterKey, Schema = model.Schema,
            Context = model.Context, BackfillModeType = BackfillModeType.Live,
        }));

        var again = (await SetupAsync(host, MarketplaceProfiles.Haven, schedules: false)).Searches[0];

        (again.SubscriptionId, again.SubscriptionStatus).Should().Be((second.Id, SubscriptionStatus.Active));
    }

    [Fact]
    public async Task Restart_ShouldAdoptALegacySearch_AndKeepItsIdSubscriptionHistoryAndSwitch()
    {
        await using var connectionString = await SetupHost.NewDatabaseAsync();
        var clock = SetupHost.NewClock();
        var files = new InMemoryFiles(new FakeFilesOptions(), clock);
        var target = OlxPipelinePlan.Declaration.Targets.Single(row => row.Key == OlxPipelinePlan.ApartmentsRent);
        const string history = """
            SELECT r.xmin::text || row_to_json(r)::text || s.xmin::text || row_to_json(s)::text
            FROM scfd.runs r JOIN scfd.subscriptions s ON s.pipeline_id = r.pipeline_id
            """;
        PipelineModel legacy;
        string stored;
        // The release before the plans: Listings' setup created the pipeline with its own name and 500 items a run.
        await using (var before = await SetupHost.StartAsync(connectionString, clock, SetupHost.Sharing(files, services =>
        {
            Compose(services);
            services.RemoveAll<PipelinePlanDeclaration>();
        })))
        {
            var sourceId = await before.ScalarAsync<Guid>("SELECT id FROM scfd.content_sources WHERE key = 'olx_uz_website'");
            legacy = await before.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.DeclarePipelineAsync(new()
            {
                ContentSourceId = sourceId, Name = "OLX · Tashkent apartments, long-term rent · Listings", Scope = new() { Url = target.Url },
                Limits = new() { MaxPages = 100, MaxItems = 500, MaxRequests = 80, MaxBytes = 1_500_000_000, MaxDuration = TimeSpan.FromHours(4), MaxProbes = 100 },
                Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(2), IsEnabled = true }],
            }));
            var tenant = await before.ValueAsync<IRegistrationBroker, TenantModel>(registry =>
                registry.RegisterTenantAsync(new() { Slug = "listings", Name = "Listing sample" }));
            await before.ValueAsync<IDeliveryBroker, SubscriptionModel>(delivery => delivery.SubscribeAsync(new()
            {
                TenantId = tenant.Id, PipelineId = legacy.Id, FilterKey = MarketplaceListingFilter.FilterKey, Schema = PostEnvelopeConstants.Schema,
                Context = new Dictionary<string, string> { ["catalog"] = "listings-sample", ["search"] = "olx-apartments-rent" }, BackfillModeType = BackfillModeType.Live,
            }));
            await before.ValueAsync<IRunBroker, RunModel>(runs => runs.StartAsync(legacy.Id, WorkType.Check));
            stored = await before.ScalarAsync<string>(history);
        }

        await using var host = await SetupHost.StartAsync(connectionString, clock, SetupHost.Sharing(files, Compose));
        var setup = await SetupAsync(host, MarketplaceProfiles.Listings, schedules: false);

        var adopted = await PipelineAsync(host, OlxPipelinePlan.ApartmentsRent);
        (adopted.Id, adopted.Name, adopted.Limits).Should().Be((legacy.Id, target.Name, target.Limits));
        adopted.Schedules.Select(row => (row.Type, row.IsEnabled)).Should().Equal((WorkType.Capture, true), (WorkType.Check, false));
        setup.Searches.Single(search => search.Key == "olx-apartments-rent").PipelineId.Should().Be(legacy.Id);
        (await host.ScalarAsync<string>(history)).Should().Be(stored, "the run and the subscription stay as stored");
        (await host.ScalarAsync<long>($"SELECT count(*) FROM scfd.subscriptions WHERE pipeline_id = '{legacy.Id}'")).Should().Be(1, "setup finds the legacy subscription");
    }

    /// <summary>Runs a setup with schedules, and a rival write between the setup's first read and its writes.</summary>
    /// <returns>The schedules the setup left off, by pipeline.</returns>
    private static async Task<IReadOnlyDictionary<Guid, IReadOnlyList<WorkType>>> RunBesideAsync(SetupHost host, bool isMarketplace, Func<Task> rival)
    {
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var held = await connection.BeginTransactionAsync();
        // Setup reads the pipelines first and its tenant next, and the rival needs no tenant.
        await using (var take = new NpgsqlCommand("LOCK TABLE scfd.tenants IN ACCESS EXCLUSIVE MODE", connection, held))
            await take.ExecuteNonQueryAsync();
        var setup = Task.Run(async () => isMarketplace
            ? (await SetupAsync(host, MarketplaceProfiles.Haven, schedules: true)).Searches.ToDictionary(row => row.PipelineId, row => row.SchedulesLeftOff)
            : (await OcharoAsync(host, schedules: true)).ContentSources.ToDictionary(row => row.PipelineId, row => row.SchedulesLeftOff));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (await host.ScalarAsync<long>("SELECT count(*) FROM pg_locks WHERE NOT granted AND relation='scfd.tenants'::regclass") == 0)
            await Task.Delay(10, deadline.Token);

        await rival();
        await held.RollbackAsync();

        return await setup;
    }

    private static void Compose(IServiceCollection services) => services.AddScfdListingContentSources().AddOcharoEventContentSources();

    private static Task<SetupHost> StartAsync() => SetupHost.StartAsync(SetupHost.NewClock(), Compose);

    private static Task<SetupHost> StartAsync(string connectionString) => SetupHost.StartAsync(connectionString, SetupHost.NewClock(), Compose);

    private static Task<MarketplaceSetup> SetupAsync(SetupHost host, MarketplaceProfile profile, bool schedules) =>
        host.ValueAsync<MarketplaceProvisioner, MarketplaceSetup>(setup => setup.EnsureAsync(profile, enableSchedules: schedules));

    private static Task<OcharoSetup> OcharoAsync(SetupHost host, bool schedules, bool selector = false) =>
        host.ValueAsync<OcharoContentSourceProvisioner, OcharoSetup>(setup => setup.EnsureAsync(enableSchedules: schedules, selector: selector));

    /// <summary>Reads each tenant's events per search as one line: type, ad and price, in log order.</summary>
    private static async Task<string[]> EventLinesAsync(SetupHost host)
    {
        var tenants = (await host.ValueAsync<IRegistrationBroker, IReadOnlyList<TenantModel>>(registry => registry.ListTenantsAsync()))
            .ToDictionary(row => row.Id, row => row.Slug);
        var targets = (await PipelinesAsync(host)).ToDictionary(row => row.Id, row => row.TargetKey);
        var lines = new List<string>();
        foreach (var row in await host.ValueAsync<IDeliveryBroker, IReadOnlyList<SubscriptionModel>>(delivery => delivery.ListSubscriptionsAsync()))
        {
            var events = (await host.EventsAsync(row.Id)).Select(item =>
            {
                var post = item.Data!.Value.GetProperty("base");

                return $"{item.Type} {post.GetProperty("title").GetString()![^5..]} {post.GetProperty("prices")[0].GetProperty("amount").GetDecimal():0}";
            });
            lines.Add($"{tenants[row.TenantId]} {targets[row.PipelineId!.Value]}: {string.Join(", ", events)}");
        }

        return [.. lines.Order(StringComparer.Ordinal)];
    }

    private static Task<IReadOnlyList<PipelineModel>> PipelinesAsync(SetupHost host) =>
        host.ValueAsync<IRegistrationBroker, IReadOnlyList<PipelineModel>>(async registry =>
            Result<IReadOnlyList<PipelineModel>>.Ok([.. ((Result<IReadOnlyList<PipelineModel>>.Success)await registry.ListPipelinesAsync()).Value
                .Where(row => OlxPipelinePlan.Declaration.Targets.Any(target => target.Key == row.TargetKey))]));

    private static async Task<PipelineModel> PipelineAsync(SetupHost host, string targetKey) => (await PipelinesAsync(host)).Single(row => row.TargetKey == targetKey);

    private static Task UpdateAsync(SetupHost host, PipelineModel pipeline, PipelineUpdate update) =>
        host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.UpdatePipelineAsync(pipeline.Id, update));
}
