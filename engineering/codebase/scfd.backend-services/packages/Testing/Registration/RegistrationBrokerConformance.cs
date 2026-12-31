using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Tenants.Enums;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using Xunit;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>The conformance suite of <see cref="IRegistrationBroker"/>, passed by every implementation.</summary>
/// <remarks>Derive a test class per implementation and supply the broker and the clock it stamps rows with.</remarks>
public abstract class RegistrationBrokerConformance
{
    /// <summary>Gets the implementation under test.</summary>
    protected abstract IRegistrationBroker Broker { get; }

    /// <summary>Gets the declarations the suite seeds its sources through: no contract call registers one.</summary>
    protected abstract IContentSourceDeclarer Declarer { get; }

    /// <summary>Gets the clock the implementation stamps rows with.</summary>
    protected abstract IUtcClock Clock { get; }

    /// <summary>Writes a schedule row's next due time, as a scheduler does.</summary>
    /// <param name="pipelineId">The pipeline.</param>
    /// <param name="kind">The row's work kind.</param>
    /// <param name="due">The time the row is next due.</param>
    protected abstract Task SetNextDueAsync(
        Guid pipelineId,
        WorkType kind,
        DateTimeOffset due);

    /// <summary>A tenant registers under its trimmed, lowercased slug and reads back.</summary>
    [Fact]
    public async Task RegisterTenant_ShouldNormalizeTheSlugAndReadBack_WhenTheSlugIsFree()
    {
        var unique = Unique();

        var tenant = (await Broker.RegisterTenantAsync(new TenantRegistration { Slug = $"  Events-{unique.ToUpperInvariant()} ", Name = " Events " })).ValueOrThrow();

        tenant.Slug.Should().Be($"events-{unique}");
        tenant.Name.Should().Be("Events");
        tenant.Status.Should().Be(TenantStatus.Active);
        tenant.IsPlatformCredentialsAllowed.Should().BeFalse();
        tenant.CreatedAtUtc.Should().BeCloseTo(Clock.UtcNow, TimeSpan.FromMinutes(1));
        (await Broker.GetTenantAsync(tenant.Id)).ValueOrThrow().Should().BeEquivalentTo(tenant);
        (await Broker.GetAllTenantsAsync()).ValueOrThrow().Should().ContainEquivalentOf(tenant);
    }

    /// <summary>A taken slug conflicts.</summary>
    [Fact]
    public async Task RegisterTenant_ShouldConflict_WhenTheSlugIsTaken()
    {
        var tenant = await TenantAsync();

        Error(await Broker.RegisterTenantAsync(new TenantRegistration { Slug = tenant.Slug.ToUpperInvariant(), Name = "Again" }))
            .Type.Should().Be(AppErrorType.Conflict);
    }

    /// <summary>A malformed slug or a blank name fails validation.</summary>
    /// <param name="slug">The tenant's slug.</param>
    /// <param name="name">The tenant's name.</param>
    [Theory]
    [InlineData("", "Name")]
    [InlineData("-leading", "Name")]
    [InlineData("has space", "Name")]
    [InlineData("under_score", "Name")]
    [InlineData("fine", "   ")]
    public async Task RegisterTenant_ShouldFailValidation_WhenTheSlugOrNameIsMalformed(string slug, string name)
    {
        Error(await Broker.RegisterTenantAsync(new TenantRegistration { Slug = slug, Name = name }))
            .Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>An unknown tenant is not found.</summary>
    [Fact]
    public async Task GetTenant_ShouldReturnNotFound_WhenNoTenantHasTheId()
    {
        Error(await Broker.GetTenantAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>An issued key returns its marked secret once; reads show the prefix and metadata only.</summary>
    [Fact]
    public async Task IssueApiKey_ShouldReturnTheSecretOnceAndKeepTheMetadata_WhenTheScopesAreTenantScopes()
    {
        var tenant = await TenantAsync();
        var expires = Clock.UtcNow.AddDays(30);

        var issued = (await Broker.IssueApiKeyAsync(tenant.Id, new ApiKeyIssue
        {
            Name = " events-service ",
            Scopes = [ScfdScopeConstants.PipelinesManage, ScfdScopeConstants.EventsRead],
            ExpiresAtUtc = expires,
        })).ValueOrThrow();

        // Identity's factory may append check characters after the random part, so the shape is checked, not a length.
        issued.Secret.Should().StartWith(ApiKeyConstants.Marker).And.MatchRegex($"^{ApiKeyConstants.Marker}[A-Za-z0-9]{{{ApiKeyConstants.RandomLength},}}$");
        issued.Secret.Should().StartWith(issued.Key.Prefix);
        issued.Key.Should().Match<ApiKeyModel>(key => key.TenantId == tenant.Id && key.Name == "events-service"
            && key.Status == ApiKeyStatus.Active && key.RevokedAtUtc == null);
        issued.Key.Scopes.Should().BeEquivalentTo([ApiKeyScopeType.PipelinesManage, ApiKeyScopeType.EventsRead]);
        issued.Key.ExpiresAtUtc.Should().BeCloseTo(expires, TimeSpan.FromMilliseconds(1));
        (await Broker.GetApiKeyAsync(issued.Key.Id)).ValueOrThrow().Should().BeEquivalentTo(issued.Key);
        (await Broker.GetAllApiKeysAsync(tenant.Id)).ValueOrThrow().Should().ContainSingle().Which.Should().BeEquivalentTo(issued.Key);
    }

    /// <summary>A key grants tenant scopes only: no operator scope, no unknown scope, at least one.</summary>
    /// <param name="scopes">The comma-separated scopes asked for.</param>
    [Theory]
    [InlineData(ScfdScopeConstants.TenantsManage)]
    [InlineData(ScfdScopeConstants.ContentSourcesManage)]
    [InlineData("pipelines:delete")]
    [InlineData("")]
    public async Task IssueApiKey_ShouldFailValidation_WhenAScopeIsNotATenantScope(string scopes)
    {
        var tenant = await TenantAsync();

        var result = await Broker.IssueApiKeyAsync(tenant.Id, new ApiKeyIssue
        {
            Name = "key",
            Scopes = scopes.Split(',', StringSplitOptions.RemoveEmptyEntries),
        });

        Error(result).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A key that would expire in the past fails validation.</summary>
    [Fact]
    public async Task IssueApiKey_ShouldFailValidation_WhenTheExpiryHasPassed()
    {
        var tenant = await TenantAsync();

        var result = await Broker.IssueApiKeyAsync(tenant.Id, new ApiKeyIssue
        {
            Name = "key",
            Scopes = [ScfdScopeConstants.PostsRead],
            ExpiresAtUtc = Clock.UtcNow.AddMinutes(-1),
        });

        Error(result).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A key for an unknown tenant is not found.</summary>
    [Fact]
    public async Task IssueApiKey_ShouldReturnNotFound_WhenTheTenantIsUnknown()
    {
        Error(await Broker.IssueApiKeyAsync(Guid.NewGuid(), new ApiKeyIssue { Name = "key", Scopes = [ScfdScopeConstants.PostsRead] }))
            .Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>A revoked key stays revoked, and revoking it again changes nothing.</summary>
    [Fact]
    public async Task RevokeApiKey_ShouldRevokeOnce_WhenTheTenantHoldsTheKey()
    {
        var tenant = await TenantAsync();
        var issued = (await Broker.IssueApiKeyAsync(tenant.Id, new ApiKeyIssue { Name = "key", Scopes = [ScfdScopeConstants.PostsRead] })).ValueOrThrow();

        var revoked = (await Broker.RevokeApiKeyAsync(tenant.Id, issued.Key.Id)).ValueOrThrow();
        var again = (await Broker.RevokeApiKeyAsync(tenant.Id, issued.Key.Id)).ValueOrThrow();

        revoked.Status.Should().Be(ApiKeyStatus.Revoked);
        revoked.RevokedAtUtc.Should().NotBeNull();
        again.RevokedAtUtc.Should().Be(revoked.RevokedAtUtc);
        (await Broker.GetApiKeyAsync(issued.Key.Id)).ValueOrThrow().Status.Should().Be(ApiKeyStatus.Revoked);
    }

    /// <summary>A key revoked through another tenant, or no key at all, is not found.</summary>
    [Fact]
    public async Task RevokeApiKey_ShouldReturnNotFound_WhenTheTenantDoesNotHoldTheKey()
    {
        var owner = await TenantAsync();
        var other = await TenantAsync();
        var issued = (await Broker.IssueApiKeyAsync(owner.Id, new ApiKeyIssue { Name = "key", Scopes = [ScfdScopeConstants.PostsRead] })).ValueOrThrow();

        Error(await Broker.RevokeApiKeyAsync(other.Id, issued.Key.Id)).Type.Should().Be(AppErrorType.NotFound);
        Error(await Broker.RevokeApiKeyAsync(owner.Id, Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
        Error(await Broker.GetApiKeyAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>A web source is stored at its declared address and starts active under the standard settings.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldStoreTheUrlAsGiven_WhenTheSpecStatesNothingElse()
    {
        var source = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("https://www.mstar.uz/events?page=2") with { ContentPublisherKey = await Declarer.PublisherKeyAsync("mstar_uz") },
        })).ValueOrThrow();

        source.Should().Match<ContentSourceModel>(model => model.Url.OriginalString == "https://www.mstar.uz/events?page=2"
            && model.RobotsPolicyType == RobotsPolicyType.Obey
            && model.RetentionClass == RegistrationConstants.StandardRetentionClass && model.Status == ContentSourceStatus.Active);
        (await Broker.GetContentSourceAsync(source.Id)).ValueOrThrow().Should().BeEquivalentTo(source);
        (await Broker.GetAllContentSourcesAsync()).ValueOrThrow().Should().ContainSingle(item => item.Id == source.Id);
    }

    /// <summary>A Telegram source is stored at <c>https://t.me/{username}</c>; a second one there conflicts.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldConflict_WhenTheAddressExists()
    {

        var first = (await Declarer.DeclareContentSourceAsync(await ContentSource(ContentSourceSpecs.Telegram("@afishauz"), "@afishauz"))).ValueOrThrow();
        var second = await Declarer.DeclareContentSourceAsync(await ContentSource(ContentSourceSpecs.Telegram("https://t.me/afishauz"), "https://t.me/afishauz"));

        first.Url.OriginalString.Should().Be("https://t.me/afishauz");
        Error(second).Type.Should().Be(AppErrorType.Conflict);
    }

    /// <summary>An unknown source is not found.</summary>
    [Fact]
    public async Task GetContentSource_ShouldReturnNotFound_WhenTheContentSourceIsUnknown() =>
        Error(await Broker.GetContentSourceAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);

    /// <summary>A read gives the settings the source's row holds, and the older switch reads true unless off.</summary>
    [Fact]
    public async Task GetContentSource_ShouldReadBackTheSettings_TheSourceHolds()
    {
        var policy = new CapabilityPolicy
        {
            Defaults = new StepCapabilityPolicy { MaxUsdPerMonth = 10m },
            Steps = new Dictionary<string, StepCapabilityPolicy>
            {
                ["contact"] = new() { Lane = "contact", MaxUsdPerMonth = 3m },
            },
            MonthUsd = 30m,
        };
        var declaration = await ContentSource($"closed-{Unique()}.example", ContentSourceReadMethod.Sitemap);
        var closed = (await Declarer.DeclareContentSourceAsync(declaration with
        {
            Spec = declaration.Spec with { Name = "Closed" },
            ModelProcessingModeType = ModelProcessingModeType.Off,
            RetentionClass = "telegram",
            CapabilityPolicy = policy,
        })).ValueOrThrow();
        var manual = (await Declarer.DeclareContentSourceAsync(
            await ContentSource($"manual-{Unique()}.example") with { ModelProcessingModeType = ModelProcessingModeType.Manual })).ValueOrThrow();

        var stored = (await Broker.GetContentSourceAsync(closed.Id)).ValueOrThrow();

        stored.Should().Match<ContentSourceModel>(model => model.Name == "Closed" && model.Status == ContentSourceStatus.Active
            && model.ModelProcessingModeType == ModelProcessingModeType.Off && !model.IsAiAllowed
            && model.RobotsPolicyType == RobotsPolicyType.Obey && model.RetentionClass == "telegram");
        stored.CapabilityPolicy.Should().BeEquivalentTo(policy);
        (await Broker.GetContentSourceAsync(manual.Id)).ValueOrThrow().Should().Match<ContentSourceModel>(
            model => model.ModelProcessingModeType == ModelProcessingModeType.Manual && model.IsAiAllowed,
            "a manual content source may still reach a model on an operator run");
    }

    /// <summary>A whole-site pipeline keys on <c>*</c> and starts active over an open source.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldStoreTheWholeSitePipelineWithItsSchedulesAndSteps_WhenTheContentSourceIsOpen()
    {
        var source = await ContentSourceAsync();
        var declaration = new PipelineDeclaration
        {
            
            ContentSourceId = source.Id,
            Name = " mstar sweep ",
            Schedules =
            [
                new ScheduleDeclaration { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) },
                new ScheduleDeclaration
                {
                    Type = WorkType.Refresh, ModeType = ScheduleModeType.Cron, Cron = "0 2 * * 1",
                    Window = new ScheduleWindow { Start = new TimeOnly(1, 0), End = new TimeOnly(6, 0) },
                },
                new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Manual, IsEnabled = false },
            ],
            Steps = new Dictionary<string, StepOverride>
            {
                ["contact"] = new() { IsEnabled = true, Lane = "contact", MaxUsdPerMonth = 5m },
            },
            Limits = new PipelineLimits { MaxRequests = 5000, MaxDuration = TimeSpan.FromHours(2) },
            AiModeType = AiModeType.Gaps,
            IsPinned = true,
        };

        var pipeline = (await Broker.DeclarePipelineAsync(declaration)).ValueOrThrow();

        pipeline.Should().Match<PipelineModel>(model => model.ScopeKey == PipelineConstants.WholeScopeKey && model.Status == PipelineStatus.Active
            && model.PauseReasonType == null && model.Name == "mstar sweep" && model.IsPinned && model.AiModeType == AiModeType.Gaps);
        pipeline.Schedules.Select(schedule => schedule.Type).Should().Equal(WorkType.PostPreviewCapture, WorkType.Refresh, WorkType.Check);
        pipeline.Schedules[0].Every.Should().Be(TimeSpan.FromHours(1));
        pipeline.Schedules[1].Should().Match<ScheduleModel>(schedule => schedule.Cron == "0 2 * * 1"
            && schedule.TimeZone == PipelineConstants.DefaultTimeZone && schedule.Window!.End == new TimeOnly(6, 0));
        pipeline.Schedules[2].IsEnabled.Should().BeFalse();
        pipeline.Schedules.Should().OnlyContain(schedule => schedule.NextDueAtUtc == null);
        pipeline.Steps.Should().BeEquivalentTo(declaration.Steps);
        pipeline.Limits.Should().BeEquivalentTo(declaration.Limits);
        (await Broker.GetPipelineAsync(pipeline.Id)).ValueOrThrow().Should().BeEquivalentTo(pipeline);
        (await Broker.GetAllPipelinesAsync()).ValueOrThrow().Should().ContainSingle(item => item.Id == pipeline.Id);
    }

    /// <summary>The scope key is canonical, so the same filter in another order is the same pipeline.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldConflict_WhenTheSameScopeIsDeclaredInAnotherOrder()
    {
        var source = await ContentSourceAsync();
        var scope = new PipelineScope
        {
            Url = "https://OLX.uz/nedvizhimost/kvartiry/arenda?search[district]=1&currency=UZS#top",
            Parameters = new Dictionary<string, string> { ["region"] = "tashkent", ["category"] = "rent" },
        };

        var first = (await Broker.DeclarePipelineAsync(Pipeline(source) with { Scope = scope })).ValueOrThrow();
        var second = await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            Scope = new PipelineScope
            {
                Url = "https://olx.uz/nedvizhimost/kvartiry/arenda?currency=UZS&search[district]=1",
                Parameters = new Dictionary<string, string> { ["category"] = " rent ", ["region"] = "tashkent" },
            },
        });

        first.ScopeKey.Should().NotBe(PipelineConstants.WholeScopeKey).And.StartWith("url=https%3A%2F%2Folx.uz%2F");
        first.ScopeKey.Should().EndWith("&category=rent&region=tashkent");
        Error(second).Type.Should().Be(AppErrorType.Conflict);
        (await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            Scope = new PipelineScope { Parameters = new Dictionary<string, string> { ["region"] = "samarkand" } },
        })).ValueOrThrow().ScopeKey.Should().Be("region=samarkand");
    }

    /// <summary>Parameters are stored trimmed, and none may take the name url.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldStoreParametersTrimmedAndRefuseOneNamedUrl()
    {
        var source = await ContentSourceAsync();
        var address = $"https://{source.Url.IdnHost}/search";
        var asParameter = new PipelineScope { Parameters = new Dictionary<string, string> { [" url "] = address } };
        var repeated = new PipelineScope { Parameters = new Dictionary<string, string> { ["region"] = "tashkent", [" region "] = "bukhara" } };

        Error(await Broker.DeclarePipelineAsync(Pipeline(source) with { Scope = asParameter })).Type.Should().Be(AppErrorType.Validation);
        Error(await Broker.DeclarePipelineAsync(Pipeline(source) with { Scope = repeated })).Type.Should().Be(AppErrorType.Validation);
        var plain = (await Broker.DeclarePipelineAsync(Pipeline(source) with { Scope = new() { Url = address } })).ValueOrThrow();
        // The same key as the stored scope, so only the scope itself tells the two apart.
        Error(await Broker.UpdatePipelineAsync(plain.Id, new() { Scope = asParameter, Schedules = [] })).Type.Should().Be(AppErrorType.Validation);
        (await Broker.GetPipelineAsync(plain.Id)).ValueOrThrow().Should().BeEquivalentTo(plain);

        var trimmed = new Dictionary<string, string> { ["region"] = "tashkent" };
        var filtered = (await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            Scope = new() { Parameters = new Dictionary<string, string> { [" region "] = " tashkent " } },
        })).ValueOrThrow();
        filtered.Scope.Parameters.Should().Equal(trimmed);
        var updated = (await Broker.UpdatePipelineAsync(plain.Id, new()
        {
            Scope = new() { Url = address, Parameters = new Dictionary<string, string> { [" region "] = " tashkent " } }, Schedules = [],
        })).ValueOrThrow();
        updated.Scope.Parameters.Should().Equal(trimmed);
    }

    /// <summary>A new pipeline starts active.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldStartActive()
    {
        var source = await ContentSourceAsync();

        (await Broker.DeclarePipelineAsync(Pipeline(source))).ValueOrThrow().Status.Should().Be(PipelineStatus.Active);
    }

    /// <summary>An unknown source or pipeline is not found.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldReturnNotFound_WhenTheContentSourceIsUnknown()
    {
        var source = await ContentSourceAsync();

        Error(await Broker.DeclarePipelineAsync(Pipeline(source) with { ContentSourceId = Guid.NewGuid() })).Type.Should().Be(AppErrorType.NotFound);
        Error(await Broker.GetPipelineAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>Malformed schedules, step overrides or limits fail validation.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldFailValidation_WhenSchedulesStepsOrLimitsAreMalformed()
    {
        var source = await ContentSourceAsync();
        var valid = Pipeline(source);

        ScheduleDeclaration Every(TimeSpan every) => new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = every };

        PipelineDeclaration[] malformed =
        [
            valid with { Schedules = [Every(TimeSpan.FromMinutes(1))] },
            valid with { Schedules = [new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Cron, Cron = "hourly" }] },
            valid with { Schedules = [Every(TimeSpan.FromHours(1)), Every(TimeSpan.FromHours(2))] },
            valid with { Schedules = [new ScheduleDeclaration { Type = WorkType.Sweep, ModeType = ScheduleModeType.Manual }] },
            valid with { Schedules = [Every(TimeSpan.FromHours(1)) with { TimeZone = "Mars/Olympus" }] },
            valid with { Schedules = [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Adaptive, Every = TimeSpan.FromHours(2), MaxEvery = TimeSpan.FromHours(1) }] },
            valid with { Steps = new Dictionary<string, StepOverride> { ["detail"] = new() { Lane = "Lane One" } } },
            valid with { Steps = new Dictionary<string, StepOverride> { ["detail"] = new() { MaxUsdPerMonth = -1 } } },
            valid with { Steps = new Dictionary<string, StepOverride> { ["has_underscore"] = new() } },
            valid with { Limits = new PipelineLimits { MaxPages = 0 } },
            valid with { Limits = new PipelineLimits { MaxItems = PipelineConstants.MaxItemsCap + 1 } },
            valid with { Scope = new PipelineScope { Url = "ftp://example.com/list" } },
        ];

        foreach (var declaration in malformed)
            Error(await Broker.DeclarePipelineAsync(declaration)).Type.Should().Be(AppErrorType.Validation, declaration.ToString());
    }

    /// <summary>A row that does not fit its kind, or its neighbour, is refused in the same words by every form.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldNameTheProblem_WhenAScheduleRowDoesNotFit()
    {
        const string BothPaths = "A section runs either capture or the Post Preview Capture and Post FollowUp Capture stages.";
        const string WrongKind = "These stage settings do not apply to this work kind.";
        var source = await ContentSourceAsync();
        var capture = Scheduled(WorkType.Capture, null);

        (ScheduleDeclaration[] Schedules, string Problem, string Field)[] refused =
        [
            ([capture, Scheduled(WorkType.PostPreviewCapture, null)], BothPaths,
                "Schedules pipelines.schedule_paths_conflict"),
            ([capture, Scheduled(WorkType.PostFollowUpCapture, null)], BothPaths,
                "Schedules pipelines.schedule_paths_conflict"),
            ([Scheduled(WorkType.PostFollowUpCapture, new() { BatchSize = 100_000 })], "The Post FollowUp Capture batch size must be 1–500.",
                "Schedules[0].Stage.BatchSize schedules.follow_up_batch_out_of_range"),
            ([Scheduled(WorkType.PostFollowUpCapture, new() { BatchSize = 4, Parallel = 1000 })], "Parallel fetches must be 1–16.",
                "Schedules[0].Stage.Parallel schedules.parallel_out_of_range"),
            ([Scheduled(WorkType.PostFollowUpCapture, new() { BatchSize = 4, WalkType = DiscoveryWalkType.New })], WrongKind,
                "Schedules[0].Stage.WalkType schedules.stage_setting_foreign"),
            ([Scheduled(WorkType.Check, new() { BatchSize = 4 })], WrongKind,
                "Schedules[0].Stage schedules.stage_setting_foreign"),
            ([Scheduled(WorkType.PostContentProcessing, new() { BatchSize = 4, Model = "x" })],
                "The saved-reading processor does not use a model; select a model processor.",
                "Schedules[0].Stage.Model schedules.model_unused"),
            ([Scheduled(WorkType.PostContentProcessing, new() { BatchSize = 100_000 })], "The Post Content Processing batch size must be 1–2000.",
                "Schedules[0].Stage.BatchSize schedules.processing_batch_out_of_range"),
            ([Scheduled(WorkType.PostPreviewCapture, new() { BatchSize = 4, GapMs = -1 })], "The request gap must be 0–60000 ms.",
                "Schedules[0].Stage.GapMs schedules.gap_out_of_range"),
            ([capture with { Window = new() { Start = new(1, 0), End = new(1, 0) } }], "A schedule window must not open and close at the same time.",
                "Schedules[0].Window schedules.window_empty"),
            ([capture with { Every = TimeSpan.FromMinutes(1) }], "An interval schedule runs every 5 minutes or more.",
                "Schedules[0].Every schedules.interval_too_short"),
            ([new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Cron, Cron = "99 * * * *" }],
                "The capture schedule's cron expression '99 * * * *' cannot be read.",
                "Schedules[0].Cron schedules.cron_unreadable"),
            ([Scheduled(WorkType.PostContentProcessing, new() { BatchSize = 4, Processor = "missing@1" })],
                "Select a registered capture processor.",
                "Schedules[0].Stage.Processor schedules.processor_unknown"),
        ];

        foreach (var (schedules, problem, field) in refused)
        {
            var error = Error(await Broker.DeclarePipelineAsync(Pipeline(source) with { Schedules = schedules }));

            (error.Type, error.Message).Should().Be((AppErrorType.Validation, problem));
            // A client reads the path as the wire writes it, in camelCase.
            error.Should().BeOfType<ValidationError>().Which.Failures.Select(failure => $"{failure.Property} {failure.Code}").Should()
                .ContainSingle().Which.Should().BeEquivalentTo(field, problem);
        }

        (await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            Schedules = [capture, Scheduled(WorkType.PostPreviewCapture, new() { BatchSize = 4, IsDisabled = true })],
        })).ValueOrThrow().Schedules.Should().HaveCount(2, "a stage that is turned off runs beside capture");
    }

    /// <summary>A stage stays turned off until an update states the switch, and then capture may not join it.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldKeepAStageTurnedOff_WhenItsNewSettingsLeaveTheSwitchOut()
    {
        var source = await ContentSourceAsync();
        var capture = Scheduled(WorkType.Capture, null);
        var declared = (await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            Schedules = [capture, Scheduled(WorkType.PostPreviewCapture, new() { BatchSize = 4, IsDisabled = true })],
        })).ValueOrThrow();

        Task<Result<PipelineModel>> SaveAsync(params ScheduleDeclaration[] schedules) =>
            Broker.UpdatePipelineAsync(declared.Id, new PipelineUpdate { Scope = declared.Scope, Schedules = schedules });
        PipelineStageOptions? Stage(PipelineModel pipeline) => pipeline.Schedules.Single(row => row.Type == WorkType.PostPreviewCapture).Stage;

        Stage((await SaveAsync(capture, Scheduled(WorkType.PostPreviewCapture, new() { BatchSize = 5 }))).ValueOrThrow())
            .Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 5, IsDisabled = true });
        var turnedOn = Scheduled(WorkType.PostPreviewCapture, new() { BatchSize = 5, IsDisabled = false });
        Error(await SaveAsync(capture, turnedOn)).Type.Should().Be(AppErrorType.Validation);
        Stage((await SaveAsync(turnedOn)).ValueOrThrow()).Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 5, IsDisabled = false });
    }

    /// <summary>Capture schedule rows read back as saved; a too short interval is refused.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldSaveTunedStages_AndRefuseIntervalsUnderTheirKindsFloor()
    {
        var source = await ContentSourceAsync();

        ScheduleDeclaration PostFollowUpCapture(TimeSpan every) => new()
        {
            Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = every,
            Stage = new() { BatchSize = 500, GapMs = 250, Parallel = 4 },
        };

        var postPreviewCapture = new ScheduleDeclaration
        {
            Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(5),
            Stage = new() { BatchSize = 1, WalkType = DiscoveryWalkType.New, GapMs = 100 },
        };

        var declared = (await Broker.DeclarePipelineAsync(Pipeline(source) with { Schedules = [postPreviewCapture, PostFollowUpCapture(TimeSpan.FromSeconds(15))] })).ValueOrThrow();

        var postFollowUpCapture = declared.Schedules.Single(row => row.Type == WorkType.PostFollowUpCapture);
        postFollowUpCapture.Every.Should().Be(TimeSpan.FromSeconds(15));
        postFollowUpCapture.Stage.Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 500, GapMs = 250, Parallel = 4 });
        declared.Schedules.Single(row => row.Type == WorkType.PostPreviewCapture).Stage
            .Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 1, WalkType = DiscoveryWalkType.New, GapMs = 100 });
        // A live scheduler may queue the 15-second row between reads, so its next due time is not compared.
        (await Broker.GetPipelineAsync(declared.Id)).ValueOrThrow().Schedules
            .Should().BeEquivalentTo(declared.Schedules, options => options.Excluding(schedule => schedule.NextDueAtUtc));

        var elsewhere = Pipeline(source) with { Scope = new() { Url = $"https://{source.Url.IdnHost}/other" } };
        Error(await Broker.DeclarePipelineAsync(elsewhere with { Schedules = [PostFollowUpCapture(TimeSpan.FromSeconds(14))] })).Type
            .Should().Be(AppErrorType.Validation);
        Error(await Broker.DeclarePipelineAsync(elsewhere with { Schedules = [postPreviewCapture with { Every = TimeSpan.FromSeconds(15) }] })).Type
            .Should().Be(AppErrorType.Validation);
        Error(await Broker.UpdatePipelineAsync(declared.Id, new PipelineUpdate
        {
            Scope = declared.Scope, Schedules = [PostFollowUpCapture(TimeSpan.FromSeconds(14))],
        })).Type.Should().Be(AppErrorType.Validation);
        (await Broker.GetPipelineAsync(declared.Id)).ValueOrThrow().Schedules
            .Should().BeEquivalentTo(declared.Schedules, options => options.Excluding(schedule => schedule.NextDueAtUtc));

        var updated = (await Broker.UpdatePipelineAsync(declared.Id, new PipelineUpdate
        {
            Scope = declared.Scope, Schedules = [PostFollowUpCapture(TimeSpan.FromSeconds(30))],
        })).ValueOrThrow();

        updated.Schedules.Single(row => row.Type == WorkType.PostFollowUpCapture).Every.Should().Be(TimeSpan.FromSeconds(30));
        (await Broker.GetPipelineAsync(declared.Id)).ValueOrThrow().Schedules.Single(row => row.Type == WorkType.PostFollowUpCapture).Stage
            .Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 500, GapMs = 250, Parallel = 4 });
    }

    /// <summary>Saved filters and cadence can change without replacing a pipeline or its schedule history.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldKeepIdentityAndDisableOmittedKinds()
    {
        var source = await ContentSourceAsync();
        var original = (await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            IsPinned = true,
            Schedules =
            [
                new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) },
                new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) },
            ],
        })).ValueOrThrow();
        var scope = new PipelineScope
        {
            Url = $"https://{source.Url.IdnHost}/search?q=fashion",
            Parameters = new Dictionary<string, string> { ["city"] = "Samarqand" },
        };
        var updated = (await Broker.UpdatePipelineAsync(original.Id, new PipelineUpdate
        {
            Name = " Saved filter ", Scope = scope,
            Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Cron, Cron = "0 9 * * *", TimeZone = "Asia/Tashkent", IsEnabled = false }],
        })).ValueOrThrow();

        updated.Id.Should().Be(original.Id);
        updated.IsPinned.Should().BeTrue();
        updated.ContentSourceId.Should().Be(original.ContentSourceId);
        updated.Name.Should().Be("Saved filter");
        updated.Scope.Should().BeEquivalentTo(scope);
        updated.Schedules.Select(row => row.Id).Should().BeEquivalentTo(original.Schedules.Select(row => row.Id));
        updated.Schedules.Should().OnlyContain(row => !row.IsEnabled);
        updated.Schedules.Single(row => row.Type == WorkType.Capture).Cron.Should().Be("0 9 * * *");
        (await Broker.GetPipelineAsync(original.Id)).ValueOrThrow().Should().BeEquivalentTo(updated);
    }

    /// <summary>An update keeps a row's next due time unless it changes when the row runs.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldKeepTheDueTime_WhileTheCadenceStays()
    {
        var source = await ContentSourceAsync();
        var row = new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) };
        var declared = (await Broker.DeclarePipelineAsync(Pipeline(source) with { Schedules = [row] })).ValueOrThrow();
        var due = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await SetNextDueAsync(declared.Id, WorkType.Capture, due);

        async Task<DateTimeOffset?> SaveAsync(ScheduleDeclaration schedule) => (await Broker.UpdatePipelineAsync(declared.Id,
            new PipelineUpdate { Name = "Renamed", Scope = declared.Scope, Schedules = [schedule] })).ValueOrThrow().Schedules.Single().NextDueAtUtc;

        (await SaveAsync(row)).Should().Be(due, "a rename does not move the cadence");
        (await SaveAsync(row with { Every = TimeSpan.FromHours(12) })).Should().BeNull("a new cadence is due afresh");
    }

    /// <summary>A schedule names the moment it was turned off, so setup can tell it from one that never ran.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldKeepWhenAScheduleWasTurnedOff_UntilItIsOnAgain()
    {
        var source = await ContentSourceAsync();
        var capture = new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) };
        var check = new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) };
        var declared = (await Broker.DeclarePipelineAsync(Pipeline(source) with { Schedules = [capture, check with { IsEnabled = false }] })).ValueOrThrow();
        declared.Schedules.Should().OnlyContain(row => row.TurnedOffAtUtc == null, "no operator turned a new row off");

        async Task<ScheduleModel[]> SaveAsync(params ScheduleDeclaration[] schedules) =>
        [
            .. (await Broker.UpdatePipelineAsync(declared.Id, new PipelineUpdate { Scope = declared.Scope, Schedules = schedules })).ValueOrThrow()
                .Schedules.OrderBy(row => row.Type),
        ];
        var off = await SaveAsync(capture with { IsEnabled = false }, check with { IsEnabled = false });
        var stillOff = await SaveAsync(capture with { IsEnabled = false });
        var on = await SaveAsync(capture, check);
        var omitted = await SaveAsync(capture);

        off.Select(row => row.TurnedOffAtUtc is null).Should().Equal([false, true], "the check row was never on");
        stillOff.Select(row => row.TurnedOffAtUtc).Should().Equal(off.Select(row => row.TurnedOffAtUtc), "a second save turns nothing off");
        on.Should().OnlyContain(row => row.IsEnabled && row.TurnedOffAtUtc == null);
        omitted.Select(row => row.TurnedOffAtUtc is null).Should().Equal([true, false], "an omitted kind is turned off");
    }

    /// <summary>A conflicting normalized URL cannot overwrite another saved filter.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldRejectDuplicateScopesAndLeaveOriginalUnchanged()
    {
        var source = await ContentSourceAsync();
        var original = (await Broker.DeclarePipelineAsync(Pipeline(source))).ValueOrThrow();
        (await Broker.DeclarePipelineAsync(Pipeline(source) with { Scope = new() { Url = $"https://{source.Url.IdnHost}/search?a=1&b=2" } })).ValueOrThrow();

        Error(await Broker.UpdatePipelineAsync(original.Id, new PipelineUpdate
        {
            Scope = new() { Url = $"https://{source.Url.IdnHost}/search?b=2&a=1" }, Schedules = [],
        })).Type.Should().Be(AppErrorType.Conflict);
        (await Broker.GetPipelineAsync(original.Id)).ValueOrThrow().Should().BeEquivalentTo(original);
    }

    /// <summary>Invalid cadence cannot partially save a URL edit.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldRejectInvalidCadenceAndUnknownIdentifiers()
    {
        var source = await ContentSourceAsync();
        var original = (await Broker.DeclarePipelineAsync(Pipeline(source))).ValueOrThrow();
        var update = new PipelineUpdate
        {
            Scope = new() { Url = $"https://{source.Url.IdnHost}/filtered" },
            Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(1) }],
        };
        Error(await Broker.UpdatePipelineAsync(original.Id, update)).Type.Should().Be(AppErrorType.Validation);
        (await Broker.GetPipelineAsync(original.Id)).ValueOrThrow().Should().BeEquivalentTo(original);
        Error(await Broker.UpdatePipelineAsync(Guid.NewGuid(), update)).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>A stated maximum of pages replaces the stored one; omitted limits keep what is stored.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldSetMaxPagesAndKeepOtherLimits_WhenLimitsAreStated()
    {
        var source = await ContentSourceAsync();
        var original = (await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            Limits = new PipelineLimits { MaxPages = 3, MaxItems = 100 },
        })).ValueOrThrow();

        PipelineUpdate Update(PipelineLimits? limits) => new() { Scope = original.Scope, Schedules = [], Limits = limits };

        var updated = (await Broker.UpdatePipelineAsync(original.Id, Update(new PipelineLimits { MaxPages = PipelineConstants.MaxPagesCap }))).ValueOrThrow();

        updated.Limits.MaxPages.Should().Be(PipelineConstants.MaxPagesCap);
        updated.Limits.MaxItems.Should().Be(100);
        (await Broker.UpdatePipelineAsync(original.Id, Update(null))).ValueOrThrow().Limits.Should().BeEquivalentTo(updated.Limits);
        Error(await Broker.UpdatePipelineAsync(original.Id, Update(new PipelineLimits { MaxPages = PipelineConstants.MaxPagesCap + 1 })))
            .Type.Should().Be(AppErrorType.Validation);
        Error(await Broker.UpdatePipelineAsync(original.Id, Update(new PipelineLimits { MaxPages = 0 }))).Type.Should().Be(AppErrorType.Validation);
        (await Broker.GetPipelineAsync(original.Id)).ValueOrThrow().Limits.MaxPages.Should().Be(PipelineConstants.MaxPagesCap);
    }

    /// <summary>A declared address as long as its column reads back as declared.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldHoldAnAddressAtItsColumnBound()
    {
        var host = $"bound-{Unique()}.example";
        var atLimit = new Uri($"https://{host}/".PadRight(ContentSourceConstants.MaxUrlLength, 'p'));
        var spec = ContentSourceSpecs.Web(host) with { Url = atLimit, ContentPublisherKey = await Declarer.PublisherKeyAsync(host) };
        var source = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration { Spec = spec })).ValueOrThrow();
        source.Url.Should().Be(atLimit);
    }

    /// <summary>A held key keeps its row and takes what is declared now; a new logo is a new file.</summary>
    [Fact]
    public async Task DeclareContentPublisher_ShouldUpdateTheRow_WhenTheKeyIsHeld()
    {
        var key = ContentSourceKeys.PublisherKey($"logo-{Unique()}");
        var spec = new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = key, Name = key.Value, Description = "A publisher with a logo." };
        var declared = (await Declarer.DeclareContentPublisherAsync(spec)).ValueOrThrow();
        declared.LogoFileId.Should().NotBeEmpty("a declared publisher always has its logo's file");

        var same = (await Declarer.DeclareContentPublisherAsync(spec)).ValueOrThrow();
        var otherLogo = new FileContentSpec
        {
            ContentType = ContentPublisherConstants.LogoContentType,
            Content = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 8 8"><circle cx="4" cy="4" r="4"/></svg>"""u8.ToArray(),
        };
        var changed = (await Declarer.DeclareContentPublisherAsync(
            spec with { Name = $"Renamed {key.Value}", Description = "A new description.", Logo = otherLogo })).ValueOrThrow();

        (same.Id, same.LogoFileId).Should().Be((declared.Id, declared.LogoFileId), "an unchanged logo keeps its file");
        changed.Should().Match<ContentPublisherDto>(publisher => publisher.Id == declared.Id && publisher.LogoFileId != declared.LogoFileId
            && publisher.Name == $"Renamed {key.Value}" && publisher.Description == "A new description.");
        (await Broker.GetAllContentPublishersAsync()).ValueOrThrow().Single(publisher => publisher.Id == declared.Id).Should().BeEquivalentTo(changed);
    }

    /// <summary>A content source files under the publisher its specification's key names, whatever its handle.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldFileItUnderThePublisherItsKeyNames()
    {
        var host = $"bare-{Guid.NewGuid():N}.example";
        var site = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(host) },
        })).ValueOrThrow();
        (await Broker.GetAllContentPublishersAsync()).ValueOrThrow().Single(publisher => publisher.Id == site.ContentPublisherId)
            .Should().Match<ContentPublisherDto>(publisher => publisher.Name == host.Replace('.', '_').Replace('-', '_'));

        var siteKey = new OrganizationKey((await Broker.GetAllContentPublishersAsync()).ValueOrThrow().Single(publisher => publisher.Id == site.ContentPublisherId).Key);
        var channel = "t" + Guid.NewGuid().ToString("N")[..12];
        var telegram = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Telegram(channel) with { ContentPublisherKey = siteKey },
        })).ValueOrThrow();
        telegram.ContentPublisherId.Should().Be(site.ContentPublisherId, "the publisher a declaration names holds every content source filed under it");
        (await Broker.GetContentSourceAsync(telegram.Id)).ValueOrThrow().ContentPublisherId.Should().Be(site.ContentPublisherId);

        var unknownKey = ContentSourceKeys.PublisherKey($"unknown-{Unique()}");
        var unknown = Error(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host) with { ContentPublisherKey = unknownKey },
        }));
        unknown.Type.Should().Be(AppErrorType.Conflict);
        unknown.Message.Should().Contain(unknownKey.Value, "the refusal names the key no publisher holds");
        (await Broker.GetAllContentSourcesAsync()).ValueOrThrow().Where(source => source.Url.IdnHost == host).Select(source => source.Id).Should().Equal(site.Id);
    }

    /// <summary>The publisher is resolved by the key alone: a key no declared publisher holds is refused.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldResolveThePublisherByItsKey_WhateverOtherPublishersExist()
    {
        var first = $"first-{Unique()}.example";
        var second = $"second-{Unique()}.example";
        var firstId = await Declarer.PublisherIdAsync(first);
        var secondKey = await Declarer.PublisherKeyAsync(second);
        var host = $"keyed-{Unique()}.example";

        var undeclared = Error(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration { Spec = ContentSourceSpecs.Web(host) }));
        undeclared.Type.Should().Be(AppErrorType.Conflict);
        undeclared.Message.Should().Contain(ContentSourceKeys.PublisherKey(host).Value, "the refusal names the key the specification carries");
        (await Broker.GetAllContentSourcesAsync()).ValueOrThrow().Should().NotContain(source => source.Key == ContentSourceKeys.SourceKey(host).Value);

        var filed = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host) with { ContentPublisherKey = secondKey },
        })).ValueOrThrow();
        filed.ContentPublisherId.Should().NotBe(firstId).And.Be((await Broker.GetAllContentPublishersAsync()).ValueOrThrow().Single(publisher => publisher.Key == secondKey.Value).Id);
    }

    /// <summary>A source key belongs to the publisher that filed it: another publisher's declaration is refused.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldRefuseAHeldKeyFromAnotherPublisher_AndKeepItsStatus()
    {
        var host = $"owned-{Unique()}.example";
        var spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(host) };
        var source = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration { Spec = spec })).ValueOrThrow();
        var intruder = await Declarer.PublisherKeyAsync($"intruder-{Unique()}.example");
        var before = (await Broker.GetContentSourceAsync(source.Id)).ValueOrThrow();

        var refused = Error(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration { Spec = spec with { ContentPublisherKey = intruder } }));

        refused.Type.Should().Be(AppErrorType.Conflict);
        var after = (await Broker.GetContentSourceAsync(source.Id)).ValueOrThrow();
        after.Status.Should().Be(ContentSourceStatus.Active).And.Be(before.Status);
        after.ContentPublisherId.Should().Be(before.ContentPublisherId);
        after.ModelProcessingModeType.Should().Be(before.ModelProcessingModeType);
        after.CatalogKey.Should().Be(before.CatalogKey);
        after.IsTurnedOn.Should().Be(before.IsTurnedOn);
        after.Should().BeEquivalentTo(before, "the refused declaration changed nothing on the source");
    }

    /// <summary>A held key takes the new name and read method; its settings and pipelines stay.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldKeepTheRunControls_WhenTheKeyIsHeld()
    {
        var host = $"held-{Unique()}.example";
        var spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(host) };
        var held = (await Declarer.DeclareContentSourceAsync(
            new ContentSourceRegistration { Spec = spec, ModelProcessingModeType = ModelProcessingModeType.Manual })).ValueOrThrow();
        var pipeline = (await Broker.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = held.Id,
            Schedules = [new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1), Stage = new() { BatchSize = 50 } }],
        })).ValueOrThrow();

        var again = (await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = spec with { Name = "Renamed", ReadMethod = ContentSourceReadMethod.Page },
        })).ValueOrThrow();
        var moved = await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration { Spec = spec with { Url = new Uri($"https://{host}/moved") } });

        again.Should().BeEquivalentTo(held with { Name = "Renamed", ReadMethod = ContentSourceReadMethod.Page });
        Error(moved).Type.Should().Be(AppErrorType.Conflict);
        (await Broker.GetContentSourceAsync(held.Id)).ValueOrThrow().Should().BeEquivalentTo(again);
        (await Broker.GetAllContentSourcesAsync()).ValueOrThrow().Count(source => source.Key == held.Key).Should().Be(1);
        (await Broker.GetPipelineAsync(pipeline.Id)).ValueOrThrow().Should().BeEquivalentTo(pipeline);
    }

    /// <summary>A pipeline declared without a name takes its section's; one that follows no section stays unnamed.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldNameThePipelineAfterItsSection_WhenTheRequestLeavesTheNameOut()
    {
        var source = await ContentSourceAsync();
        string sitemap = $"https://{source.Url.IdnHost}/sitemap.xml";

        var section = (await Broker.DeclarePipelineAsync(Pipeline(source) with { Scope = new() { Url = sitemap } })).ValueOrThrow();
        var page = (await Broker.DeclarePipelineAsync(Pipeline(source) with { Scope = new() { Url = $"https://{source.Url.IdnHost}/news" } })).ValueOrThrow();
        var whole = (await Broker.DeclarePipelineAsync(Pipeline(source))).ValueOrThrow();

        section.Name.Should().Be($"{source.Name} · Sitemap");
        (await Broker.GetPipelineAsync(section.Id)).ValueOrThrow().Name.Should().Be(section.Name);
        page.Name.Should().BeNull("no declared section starts there");
        whole.Name.Should().BeNull("the whole source is no section");
    }

    /// <summary>Returns twelve lowercase hex characters, unique per call.</summary>
    protected static string Unique() => Guid.NewGuid().ToString("N")[..12];

    /// <summary>Registers a fresh tenant.</summary>
    protected async Task<TenantModel> TenantAsync() =>
        (await Broker.RegisterTenantAsync(new TenantRegistration { Slug = $"tenant-{Unique()}", Name = "Tenant" })).ValueOrThrow();

    /// <summary>Builds a minimal web source declaration under a publisher the host names.</summary>
    /// <param name="host">The site's host name.</param>
    /// <param name="readMethod">The way the site is read; a page by default.</param>
    protected Task<ContentSourceRegistration> ContentSource(string host, ContentSourceReadMethod readMethod = ContentSourceReadMethod.Page) =>
        ContentSource(ContentSourceSpecs.Web(host, readMethod), host);

    /// <summary>Builds a minimal source declaration under a publisher a name gives.</summary>
    /// <param name="spec">The source's specification.</param>
    /// <param name="publisher">The name the publisher is known by.</param>
    protected async Task<ContentSourceRegistration> ContentSource(ContentSourceSpec spec, string publisher) => new()
    {
        Spec = spec with { ContentPublisherKey = await Declarer.PublisherKeyAsync(publisher) },
    };

    /// <summary>Declares a fresh web source.</summary>
    protected async Task<ContentSourceModel> ContentSourceAsync() =>
        (await Declarer.DeclareContentSourceAsync(await ContentSource($"site-{Unique()}.example", ContentSourceReadMethod.Sitemap))).ValueOrThrow();

    /// <summary>Builds a minimal pipeline declaration over a source.</summary>
    /// <param name="source">The source the pipeline is declared over.</param>
    protected static PipelineDeclaration Pipeline(ContentSourceModel source) =>
        new() { ContentSourceId = source.Id };

    private static ScheduleDeclaration Scheduled(WorkType type, PipelineStageOptions? stage) =>
        new() { Type = type, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6), Stage = stage };

    /// <summary>Returns the failure, failing the test when the broker succeeded.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="result">The broker's result.</param>
    protected static AppError Error<T>(Result<T> result) where T : notnull =>
        result is Result<T>.Failure failure
            ? failure.Error
            : throw new Xunit.Sdk.XunitException($"Expected a failure, got {((Result<T>.Success)result).Value}.");
}
