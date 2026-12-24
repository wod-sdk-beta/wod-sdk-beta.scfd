using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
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

    /// <summary>A tenant registers under its trimmed, lowercased slug and reads back.</summary>
    [Fact]
    public async Task RegisterTenant_ShouldNormalizeTheSlugAndReadBack_WhenTheSlugIsFree()
    {
        var unique = Unique();

        var tenant = Value(await Broker.RegisterTenantAsync(new TenantRegistration { Slug = $"  Events-{unique.ToUpperInvariant()} ", Name = " Events " }));

        tenant.Slug.Should().Be($"events-{unique}");
        tenant.Name.Should().Be("Events");
        tenant.Status.Should().Be(TenantStatus.Active);
        tenant.IsPlatformCredentialsAllowed.Should().BeFalse();
        tenant.CreatedAtUtc.Should().BeCloseTo(Clock.UtcNow, TimeSpan.FromMinutes(1));
        Value(await Broker.GetTenantAsync(tenant.Id)).Should().BeEquivalentTo(tenant);
        Value(await Broker.ListTenantsAsync()).Should().ContainEquivalentOf(tenant);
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

        var issued = Value(await Broker.IssueApiKeyAsync(tenant.Id, new ApiKeyIssue
        {
            Name = " events-service ",
            Scopes = [ScfdScopeConstants.PipelinesManage, ScfdScopeConstants.EventsRead],
            ExpiresAtUtc = expires,
        }));

        // Identity's factory may append check characters after the random part, so the shape is checked, not a length.
        issued.Secret.Should().StartWith(ApiKeyConstants.Marker).And.MatchRegex($"^{ApiKeyConstants.Marker}[A-Za-z0-9]{{{ApiKeyConstants.RandomLength},}}$");
        issued.Secret.Should().StartWith(issued.Key.Prefix);
        issued.Key.Should().Match<ApiKeyModel>(key => key.TenantId == tenant.Id && key.Name == "events-service"
            && key.Status == ApiKeyStatus.Active && key.RevokedAtUtc == null);
        issued.Key.Scopes.Should().BeEquivalentTo([ApiKeyScopeType.PipelinesManage, ApiKeyScopeType.EventsRead]);
        issued.Key.ExpiresAtUtc.Should().BeCloseTo(expires, TimeSpan.FromMilliseconds(1));
        Value(await Broker.GetApiKeyAsync(issued.Key.Id)).Should().BeEquivalentTo(issued.Key);
        Value(await Broker.ListApiKeysAsync(tenant.Id)).Should().ContainSingle().Which.Should().BeEquivalentTo(issued.Key);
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
        var issued = Value(await Broker.IssueApiKeyAsync(tenant.Id, new ApiKeyIssue { Name = "key", Scopes = [ScfdScopeConstants.PostsRead] }));

        var revoked = Value(await Broker.RevokeApiKeyAsync(tenant.Id, issued.Key.Id));
        var again = Value(await Broker.RevokeApiKeyAsync(tenant.Id, issued.Key.Id));

        revoked.Status.Should().Be(ApiKeyStatus.Revoked);
        revoked.RevokedAtUtc.Should().NotBeNull();
        again.RevokedAtUtc.Should().Be(revoked.RevokedAtUtc);
        Value(await Broker.GetApiKeyAsync(issued.Key.Id)).Status.Should().Be(ApiKeyStatus.Revoked);
    }

    /// <summary>A key revoked through another tenant, or no key at all, is not found.</summary>
    [Fact]
    public async Task RevokeApiKey_ShouldReturnNotFound_WhenTheTenantDoesNotHoldTheKey()
    {
        var owner = await TenantAsync();
        var other = await TenantAsync();
        var issued = Value(await Broker.IssueApiKeyAsync(owner.Id, new ApiKeyIssue { Name = "key", Scopes = [ScfdScopeConstants.PostsRead] }));

        Error(await Broker.RevokeApiKeyAsync(other.Id, issued.Key.Id)).Type.Should().Be(AppErrorType.NotFound);
        Error(await Broker.RevokeApiKeyAsync(owner.Id, Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
        Error(await Broker.GetApiKeyAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>A web source is stored at its declared address, with the permissive posture switches.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldStoreTheUrlAsGivenAndApplyPermissiveDefaults_WhenOnlyTheRequiredFieldsAreGiven()
    {

        var source = Value(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("https://www.mstar.uz/events?page=2") with { ContentPublisherKey = await Declarer.PublisherKeyAsync("mstar_uz") },
        }));

        source.Should().Match<ContentSourceModel>(model => model.Url.OriginalString == "https://www.mstar.uz/events?page=2"
            && model.IsAiAllowed
            && model.RobotsPolicyType == RobotsPolicyType.Obey
            && model.RetentionClass == RegistrationConstants.StandardRetentionClass && model.Status == ContentSourceStatus.Active);
        Value(await Broker.GetContentSourceAsync(source.Id)).Should().BeEquivalentTo(source);
        Value(await Broker.ListContentSourcesAsync()).Should().ContainSingle(item => item.Id == source.Id);
    }

    /// <summary>A Telegram source is stored at <c>https://t.me/{username}</c>; a second one there conflicts.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldConflict_WhenTheAddressExists()
    {

        var first = Value(await Declarer.DeclareContentSourceAsync(await ContentSource(ContentSourceSpecs.Telegram("@afishauz"), "@afishauz")));
        var second = await Declarer.DeclareContentSourceAsync(await ContentSource(ContentSourceSpecs.Telegram("https://t.me/afishauz"), "https://t.me/afishauz"));

        first.Url.OriginalString.Should().Be("https://t.me/afishauz");
        Error(second).Type.Should().Be(AppErrorType.Conflict);
    }

    /// <summary>An unknown source is not found.</summary>
    [Fact]
    public async Task GetContentSource_ShouldReturnNotFound_WhenTheContentSourceIsUnknown() =>
        Error(await Broker.GetContentSourceAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);

    /// <summary>An unseeded retention class fails validation.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldFailValidation_WhenTheRetentionClassIsNotSeeded()
    {
        var declaration = await ContentSource("example.com");

        Error(await Declarer.DeclareContentSourceAsync(declaration with { RetentionClass = "forever" })).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A source's posture switches and capability policy read back as registered.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldKeepThePostureAndCapabilityPolicy_WhenTheyAreGiven()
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

        var declaration = await ContentSource("olx.uz", ContentSourceReadMethod.Sitemap);
        var source = Value(await Declarer.DeclareContentSourceAsync(declaration with
        {
            Spec = declaration.Spec with { Name = "OLX" },
            ModelProcessingModeType = ModelProcessingModeType.Off,
            RetentionClass = "telegram",
            CapabilityPolicy = policy,
        }));

        source.Should().Match<ContentSourceModel>(model => !model.IsAiAllowed
            && model.RobotsPolicyType == RobotsPolicyType.Obey && model.RetentionClass == "telegram");
        source.CapabilityPolicy.Should().BeEquivalentTo(policy);
        source.Name.Should().Be("OLX");
        var stored = Value(await Broker.GetContentSourceAsync(source.Id));
        stored.Name.Should().Be(source.Name);
        stored.CapabilityPolicy.Should().BeEquivalentTo(policy);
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

        var pipeline = Value(await Broker.DeclarePipelineAsync(declaration));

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
        Value(await Broker.GetPipelineAsync(pipeline.Id)).Should().BeEquivalentTo(pipeline);
        Value(await Broker.ListPipelinesAsync()).Should().ContainSingle(item => item.Id == pipeline.Id);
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

        var first = Value(await Broker.DeclarePipelineAsync(Pipeline(source) with { Scope = scope }));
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
        Value(await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            Scope = new PipelineScope { Parameters = new Dictionary<string, string> { ["region"] = "samarkand" } },
        })).ScopeKey.Should().Be("region=samarkand");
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
        var plain = Value(await Broker.DeclarePipelineAsync(Pipeline(source) with { Scope = new() { Url = address } }));
        // The same key as the stored scope, so only the scope itself tells the two apart.
        Error(await Broker.UpdatePipelineAsync(plain.Id, new() { Scope = asParameter, Schedules = [] })).Type.Should().Be(AppErrorType.Validation);
        Value(await Broker.GetPipelineAsync(plain.Id)).Should().BeEquivalentTo(plain);

        var trimmed = new Dictionary<string, string> { ["region"] = "tashkent" };
        var filtered = Value(await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            Scope = new() { Parameters = new Dictionary<string, string> { [" region "] = " tashkent " } },
        }));
        filtered.Scope.Parameters.Should().Equal(trimmed);
        var updated = Value(await Broker.UpdatePipelineAsync(plain.Id, new()
        {
            Scope = new() { Url = address, Parameters = new Dictionary<string, string> { [" region "] = " tashkent " } }, Schedules = [],
        }));
        updated.Scope.Parameters.Should().Equal(trimmed);
    }

    /// <summary>A new pipeline starts active.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldStartActive()
    {
        var source = await ContentSourceAsync();

        Value(await Broker.DeclarePipelineAsync(Pipeline(source))).Status.Should().Be(PipelineStatus.Active);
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

        (ScheduleDeclaration[] Schedules, string Problem)[] refused =
        [
            ([capture, Scheduled(WorkType.PostPreviewCapture, null)], BothPaths),
            ([capture, Scheduled(WorkType.PostFollowUpCapture, null)], BothPaths),
            ([Scheduled(WorkType.PostFollowUpCapture, new() { BatchSize = 100_000 })], "The Post FollowUp Capture batch size must be 1–500."),
            ([Scheduled(WorkType.PostFollowUpCapture, new() { BatchSize = 4, Parallel = 1000 })], "Parallel fetches must be 1–16."),
            ([Scheduled(WorkType.PostFollowUpCapture, new() { BatchSize = 4, WalkType = DiscoveryWalkType.New })], WrongKind),
            ([Scheduled(WorkType.Check, new() { BatchSize = 4 })], WrongKind),
            ([Scheduled(WorkType.PostContentProcessing, new() { BatchSize = 4, Model = "x" })],
                "The saved-reading processor does not use a model; select a model processor."),
            ([Scheduled(WorkType.PostContentProcessing, new() { BatchSize = 100_000 })], "The Post Content Processing batch size must be 1–2000."),
            ([Scheduled(WorkType.PostPreviewCapture, new() { BatchSize = 4, GapMs = -1 })], "The request gap must be 0–60000 ms."),
            ([capture with { Window = new() { Start = new(1, 0), End = new(1, 0) } }], "A schedule window must not open and close at the same time."),
            ([capture with { Every = TimeSpan.FromMinutes(1) }], "An interval schedule runs every 5 minutes or more."),
        ];

        foreach (var (schedules, problem) in refused)
        {
            var error = Error(await Broker.DeclarePipelineAsync(Pipeline(source) with { Schedules = schedules }));

            (error.Type, error.Message).Should().Be((AppErrorType.Validation, problem));
        }

        Value(await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            Schedules = [capture, Scheduled(WorkType.PostPreviewCapture, new() { BatchSize = 4, IsDisabled = true })],
        })).Schedules.Should().HaveCount(2, "a stage that is turned off runs beside capture");
    }

    /// <summary>A stage stays turned off until an update states the switch, and then capture may not join it.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldKeepAStageTurnedOff_WhenItsNewSettingsLeaveTheSwitchOut()
    {
        var source = await ContentSourceAsync();
        var capture = Scheduled(WorkType.Capture, null);
        var declared = Value(await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            Schedules = [capture, Scheduled(WorkType.PostPreviewCapture, new() { BatchSize = 4, IsDisabled = true })],
        }));

        Task<Result<PipelineModel>> SaveAsync(params ScheduleDeclaration[] schedules) =>
            Broker.UpdatePipelineAsync(declared.Id, new PipelineUpdate { Scope = declared.Scope, Schedules = schedules });
        PipelineStageOptions? Stage(PipelineModel pipeline) => pipeline.Schedules.Single(row => row.Type == WorkType.PostPreviewCapture).Stage;

        Stage(Value(await SaveAsync(capture, Scheduled(WorkType.PostPreviewCapture, new() { BatchSize = 5 }))))
            .Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 5, IsDisabled = true });
        var turnedOn = Scheduled(WorkType.PostPreviewCapture, new() { BatchSize = 5, IsDisabled = false });
        Error(await SaveAsync(capture, turnedOn)).Type.Should().Be(AppErrorType.Validation);
        Stage(Value(await SaveAsync(turnedOn))).Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 5, IsDisabled = false });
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

        var declared = Value(await Broker.DeclarePipelineAsync(Pipeline(source) with { Schedules = [postPreviewCapture, PostFollowUpCapture(TimeSpan.FromSeconds(15))] }));

        var postFollowUpCapture = declared.Schedules.Single(row => row.Type == WorkType.PostFollowUpCapture);
        postFollowUpCapture.Every.Should().Be(TimeSpan.FromSeconds(15));
        postFollowUpCapture.Stage.Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 500, GapMs = 250, Parallel = 4 });
        declared.Schedules.Single(row => row.Type == WorkType.PostPreviewCapture).Stage
            .Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 1, WalkType = DiscoveryWalkType.New, GapMs = 100 });
        // A live scheduler may queue the 15-second row between reads, so its next due time is not compared.
        Value(await Broker.GetPipelineAsync(declared.Id)).Schedules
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
        Value(await Broker.GetPipelineAsync(declared.Id)).Schedules
            .Should().BeEquivalentTo(declared.Schedules, options => options.Excluding(schedule => schedule.NextDueAtUtc));

        var updated = Value(await Broker.UpdatePipelineAsync(declared.Id, new PipelineUpdate
        {
            Scope = declared.Scope, Schedules = [PostFollowUpCapture(TimeSpan.FromSeconds(30))],
        }));

        updated.Schedules.Single(row => row.Type == WorkType.PostFollowUpCapture).Every.Should().Be(TimeSpan.FromSeconds(30));
        Value(await Broker.GetPipelineAsync(declared.Id)).Schedules.Single(row => row.Type == WorkType.PostFollowUpCapture).Stage
            .Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 500, GapMs = 250, Parallel = 4 });
    }

    /// <summary>Saved filters and cadence can change without replacing a pipeline or its schedule history.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldKeepIdentityAndDisableOmittedKinds()
    {
        var source = await ContentSourceAsync();
        var original = Value(await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            IsPinned = true,
            Schedules =
            [
                new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) },
                new() { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) },
            ],
        }));
        var scope = new PipelineScope
        {
            Url = $"https://{source.Url.IdnHost}/search?q=fashion",
            Parameters = new Dictionary<string, string> { ["city"] = "Samarqand" },
        };
        var updated = Value(await Broker.UpdatePipelineAsync(original.Id, new PipelineUpdate
        {
            Name = " Saved filter ", Scope = scope,
            Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Cron, Cron = "0 9 * * *", TimeZone = "Asia/Tashkent", IsEnabled = false }],
        }));

        updated.Id.Should().Be(original.Id);
        updated.IsPinned.Should().BeTrue();
        updated.ContentSourceId.Should().Be(original.ContentSourceId);
        updated.Name.Should().Be("Saved filter");
        updated.Scope.Should().BeEquivalentTo(scope);
        updated.Schedules.Select(row => row.Id).Should().BeEquivalentTo(original.Schedules.Select(row => row.Id));
        updated.Schedules.Should().OnlyContain(row => !row.IsEnabled);
        updated.Schedules.Single(row => row.Type == WorkType.Capture).Cron.Should().Be("0 9 * * *");
        Value(await Broker.GetPipelineAsync(original.Id)).Should().BeEquivalentTo(updated);
    }

    /// <summary>A schedule names the moment it was turned off, so setup can tell it from one that never ran.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldKeepWhenAScheduleWasTurnedOff_UntilItIsOnAgain()
    {
        var source = await ContentSourceAsync();
        var capture = new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) };
        var check = new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) };
        var declared = Value(await Broker.DeclarePipelineAsync(Pipeline(source) with { Schedules = [capture, check with { IsEnabled = false }] }));
        declared.Schedules.Should().OnlyContain(row => row.TurnedOffAtUtc == null, "no operator turned a new row off");

        async Task<ScheduleModel[]> SaveAsync(params ScheduleDeclaration[] schedules) =>
        [
            .. Value(await Broker.UpdatePipelineAsync(declared.Id, new PipelineUpdate { Scope = declared.Scope, Schedules = schedules }))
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
        var original = Value(await Broker.DeclarePipelineAsync(Pipeline(source)));
        Value(await Broker.DeclarePipelineAsync(Pipeline(source) with { Scope = new() { Url = $"https://{source.Url.IdnHost}/search?a=1&b=2" } }));

        Error(await Broker.UpdatePipelineAsync(original.Id, new PipelineUpdate
        {
            Scope = new() { Url = $"https://{source.Url.IdnHost}/search?b=2&a=1" }, Schedules = [],
        })).Type.Should().Be(AppErrorType.Conflict);
        Value(await Broker.GetPipelineAsync(original.Id)).Should().BeEquivalentTo(original);
    }

    /// <summary>Invalid cadence cannot partially save a URL edit.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldRejectInvalidCadenceAndUnknownIdentifiers()
    {
        var source = await ContentSourceAsync();
        var original = Value(await Broker.DeclarePipelineAsync(Pipeline(source)));
        var update = new PipelineUpdate
        {
            Scope = new() { Url = $"https://{source.Url.IdnHost}/filtered" },
            Schedules = [new() { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromMinutes(1) }],
        };
        Error(await Broker.UpdatePipelineAsync(original.Id, update)).Type.Should().Be(AppErrorType.Validation);
        Value(await Broker.GetPipelineAsync(original.Id)).Should().BeEquivalentTo(original);
        Error(await Broker.UpdatePipelineAsync(Guid.NewGuid(), update)).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>A stated maximum of pages replaces the stored one; omitted limits keep what is stored.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldSetMaxPagesAndKeepOtherLimits_WhenLimitsAreStated()
    {
        var source = await ContentSourceAsync();
        var original = Value(await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            Limits = new PipelineLimits { MaxPages = 3, MaxItems = 100 },
        }));

        PipelineUpdate Update(PipelineLimits? limits) => new() { Scope = original.Scope, Schedules = [], Limits = limits };

        var updated = Value(await Broker.UpdatePipelineAsync(original.Id, Update(new PipelineLimits { MaxPages = PipelineConstants.MaxPagesOnUpdate })));

        updated.Limits.MaxPages.Should().Be(PipelineConstants.MaxPagesOnUpdate);
        updated.Limits.MaxItems.Should().Be(100);
        Value(await Broker.UpdatePipelineAsync(original.Id, Update(null))).Limits.Should().BeEquivalentTo(updated.Limits);
        Error(await Broker.UpdatePipelineAsync(original.Id, Update(new PipelineLimits { MaxPages = PipelineConstants.MaxPagesOnUpdate + 1 })))
            .Type.Should().Be(AppErrorType.Validation);
        Error(await Broker.UpdatePipelineAsync(original.Id, Update(new PipelineLimits { MaxPages = 0 }))).Type.Should().Be(AppErrorType.Validation);
        Value(await Broker.GetPipelineAsync(original.Id)).Limits.MaxPages.Should().Be(PipelineConstants.MaxPagesOnUpdate);
    }

    /// <summary>A declared address as long as its column reads back as declared.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldHoldAnAddressAtItsColumnBound()
    {
        var host = $"bound-{Unique()}.example";
        var atLimit = new Uri($"https://{host}/".PadRight(ContentSourceConstants.MaxUrlLength, 'p'));
        var spec = ContentSourceSpecs.Web(host) with { Url = atLimit, ContentPublisherKey = await Declarer.PublisherKeyAsync(host) };
        var source = Value(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration { Spec = spec }));
        source.Url.Should().Be(atLimit);
    }

    /// <summary>A declared publisher carries the Files identifier of its logo; a repeat declaration keeps that logo.</summary>
    [Fact]
    public async Task DeclareContentPublisher_ShouldKeepALogoFile_AndNotReplaceItOnARepeat()
    {
        var key = ContentSourceKeys.PublisherKey($"logo-{Unique()}");
        var spec = new ContentPublisherSpec { Logo = ContentPublisherTestLogo.Svg, Key = key, Name = key.Value, Description = "A publisher with a logo." };

        var declared = Value(await Declarer.DeclareContentPublisherAsync(spec));
        declared.LogoFileId.Should().NotBeEmpty("a declared publisher always has its logo's file");

        var otherLogo = new FileContentSpec
        {
            ContentType = ContentPublisherConstants.LogoContentType,
            Content = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 8 8"><circle cx="4" cy="4" r="4"/></svg>"""u8.ToArray(),
        };
        var repeated = Value(await Declarer.DeclareContentPublisherAsync(spec with { Logo = otherLogo }));

        repeated.Id.Should().Be(declared.Id);
        repeated.LogoFileId.Should().Be(declared.LogoFileId, "a publisher that exists keeps its logo; a new logo is not uploaded");
        Value(await Broker.ListContentPublishersAsync()).Single(publisher => publisher.Id == declared.Id).LogoFileId.Should().Be(declared.LogoFileId);
    }

    /// <summary>A content source files under the publisher its specification's key names, whatever its handle.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldFileItUnderThePublisherItsKeyNames()
    {
        var host = $"bare-{Guid.NewGuid():N}.example";
        var site = Value(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(host) },
        }));
        Value(await Broker.ListContentPublishersAsync()).Single(publisher => publisher.Id == site.ContentPublisherId)
            .Should().Match<ContentPublisherDto>(publisher => publisher.Name == host.Replace('.', '_').Replace('-', '_'));

        var siteKey = new OrganizationKey(Value(await Broker.ListContentPublishersAsync()).Single(publisher => publisher.Id == site.ContentPublisherId).Key);
        var channel = "t" + Guid.NewGuid().ToString("N")[..12];
        var telegram = Value(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Telegram(channel) with { ContentPublisherKey = siteKey },
        }));
        telegram.ContentPublisherId.Should().Be(site.ContentPublisherId, "the publisher a declaration names holds every content source filed under it");
        Value(await Broker.GetContentSourceAsync(telegram.Id)).ContentPublisherId.Should().Be(site.ContentPublisherId);

        var unknownKey = ContentSourceKeys.PublisherKey($"unknown-{Unique()}");
        var unknown = Error(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host) with { ContentPublisherKey = unknownKey },
        }));
        unknown.Type.Should().Be(AppErrorType.NotFound);
        unknown.Message.Should().Contain(unknownKey.Value, "the refusal names the key no publisher holds");
        Value(await Broker.ListContentSourcesAsync()).Where(source => source.Url.IdnHost == host).Select(source => source.Id).Should().Equal(site.Id);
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
        undeclared.Type.Should().Be(AppErrorType.NotFound);
        undeclared.Message.Should().Contain(ContentSourceKeys.PublisherKey(host).Value, "the refusal names the key the specification carries");
        Value(await Broker.ListContentSourcesAsync()).Should().NotContain(source => source.Key == ContentSourceKeys.SourceKey(host).Value);

        var filed = Value(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host) with { ContentPublisherKey = secondKey },
        }));
        filed.ContentPublisherId.Should().NotBe(firstId).And.Be(Value(await Broker.ListContentPublishersAsync()).Single(publisher => publisher.Key == secondKey.Value).Id);
    }

    /// <summary>A source key belongs to the publisher that filed it: another publisher's declaration is refused.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldRefuseAHeldKeyFromAnotherPublisher_AndKeepItsStatus()
    {
        var host = $"owned-{Unique()}.example";
        var spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(host) };
        var source = Value(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration { Spec = spec }));
        var intruder = await Declarer.PublisherKeyAsync($"intruder-{Unique()}.example");
        var before = Value(await Broker.GetContentSourceAsync(source.Id));

        var refused = Error(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration { Spec = spec with { ContentPublisherKey = intruder }, IsPaused = true }));

        refused.Type.Should().Be(AppErrorType.Conflict);
        var after = Value(await Broker.GetContentSourceAsync(source.Id));
        after.Status.Should().Be(ContentSourceStatus.Active).And.Be(before.Status);
        after.ContentPublisherId.Should().Be(before.ContentPublisherId);
        after.ModelProcessingModeType.Should().Be(before.ModelProcessingModeType);
        after.CatalogKey.Should().Be(before.CatalogKey);
        after.IsTurnedOn.Should().Be(before.IsTurnedOn);
        after.Should().BeEquivalentTo(before, "the refused declaration changed nothing on the source");
    }

    /// <summary>A source whose specification names no publisher is refused; none is derived from its handle.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldFail_WhenNoPublisherIsNamed()
    {
        var handle = $"unnamed-{Unique()}.example";

        var refused = Error(await Declarer.DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(handle) with { ContentPublisherKey = new OrganizationKey(string.Empty) },
        }));

        refused.Type.Should().Be(AppErrorType.NotFound);
        Value(await Broker.ListContentPublishersAsync()).Should().NotContain(publisher => publisher.Name == handle);
        Value(await Broker.ListContentSourcesAsync()).Should().NotContain(source => source.Key == ContentSourceKeys.SourceKey(handle).Value);
    }

    /// <summary>A declaration sets the source's mode and pause; the older switch reads true unless off.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldSetTheRunControls_FromTheDeclaration()
    {
        var manual = Value(await Declarer.DeclareContentSourceAsync(await RunControlsAsync("manual", ModelProcessingModeType.Manual, isPaused: true)));

        manual.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
        manual.IsAiAllowed.Should().BeTrue("a manual content source may still reach a model on an operator run");
        manual.Status.Should().Be(ContentSourceStatus.Paused);

        var closed = Value(await Declarer.DeclareContentSourceAsync(await RunControlsAsync("closed", ModelProcessingModeType.Off)));

        closed.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
        closed.IsAiAllowed.Should().BeFalse();
        closed.Status.Should().Be(ContentSourceStatus.Active);
        Value(await Broker.GetContentSourceAsync(manual.Id)).Should().BeEquivalentTo(manual);
    }

    /// <summary>A repeated declaration of a held key overwrites its pause and mode and keeps the source.</summary>
    [Fact]
    public async Task DeclareContentSource_ShouldOverwriteTheRunControls_WhenTheKeyIsHeld()
    {
        var held = Value(await Declarer.DeclareContentSourceAsync(await RunControlsAsync("held", ModelProcessingModeType.Auto)));
        var pipeline = Value(await Broker.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = held.Id,
            Schedules = [new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1), Stage = new() { BatchSize = 50 } }],
        }));

        var paused = Value(await Declarer.DeclareContentSourceAsync(await RunControlsAsync("held", ModelProcessingModeType.Off, isPaused: true)));

        paused.Id.Should().Be(held.Id);
        paused.Status.Should().Be(ContentSourceStatus.Paused);
        paused.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
        Value(await Declarer.DeclareContentSourceAsync(await RunControlsAsync("held", ModelProcessingModeType.Off, isPaused: true)))
            .StateSinceUtc.Should().Be(paused.StateSinceUtc);
        Value(await Broker.GetPipelineAsync(pipeline.Id)).Should().BeEquivalentTo(pipeline);

        var resumed = Value(await Declarer.DeclareContentSourceAsync(await RunControlsAsync("held", ModelProcessingModeType.Manual, isPaused: false)));

        resumed.Status.Should().Be(ContentSourceStatus.Active);
        resumed.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
        Value(await Broker.ListContentSourcesAsync()).Count(source => source.Key == held.Key).Should().Be(1);
        Value(await Broker.GetPipelineAsync(pipeline.Id)).Should().BeEquivalentTo(pipeline);
    }

    private readonly Dictionary<string, string> controlHandles = [];

    private async Task<ContentSourceRegistration> RunControlsAsync(string name, ModelProcessingModeType mode, bool isPaused = false)
    {
        var handle = controlHandles.TryGetValue(name, out var known) ? known : controlHandles[name] = $"{name}-{Unique()}.example";

        return new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Declarer.PublisherKeyAsync(handle) },
            ModelProcessingModeType = mode,
            IsPaused = isPaused,
        };
    }

    /// <summary>Returns twelve lowercase hex characters, unique per call.</summary>
    protected static string Unique() => Guid.NewGuid().ToString("N")[..12];

    /// <summary>Registers a fresh tenant.</summary>
    protected async Task<TenantModel> TenantAsync() =>
        Value(await Broker.RegisterTenantAsync(new TenantRegistration { Slug = $"tenant-{Unique()}", Name = "Tenant" }));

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
        Value(await Declarer.DeclareContentSourceAsync(await ContentSource($"site-{Unique()}.example", ContentSourceReadMethod.Sitemap)));

    /// <summary>Builds a minimal pipeline declaration over a source.</summary>
    /// <param name="source">The source the pipeline is declared over.</param>
    protected static PipelineDeclaration Pipeline(ContentSourceModel source) =>
        new() { ContentSourceId = source.Id };

    private static ScheduleDeclaration Scheduled(WorkType type, PipelineStageOptions? stage) =>
        new() { Type = type, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6), Stage = stage };

    /// <summary>Returns the success value, failing the test with the broker's own error otherwise.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="result">The broker's result.</param>
    protected static T Value<T>(Result<T> result) where T : notnull =>
        result is Result<T>.Success success
            ? success.Value
            : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    /// <summary>Returns the failure, failing the test when the broker succeeded.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="result">The broker's result.</param>
    protected static AppError Error<T>(Result<T> result) where T : notnull =>
        result is Result<T>.Failure failure
            ? failure.Error
            : throw new Xunit.Sdk.XunitException($"Expected a failure, got {((Result<T>.Success)result).Value}.");
}
