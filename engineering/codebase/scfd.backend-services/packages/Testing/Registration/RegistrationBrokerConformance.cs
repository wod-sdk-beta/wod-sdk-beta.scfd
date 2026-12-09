using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants.Enums;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;
using Xunit;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>The conformance suite of <see cref="IRegistrationBroker"/>: one set of rules every implementation passes.</summary>
/// <remarks>Derive a test class per implementation — the module, the client against a host, the fake — and supply the
/// broker and the clock it stamps rows with. Every case makes its own tenants and sources, so the suite runs over a store
/// that other cases share; the one pool is reused when it exists.</remarks>
public abstract class RegistrationBrokerConformance
{
    /// <summary>Gets the implementation under test.</summary>
    protected abstract IRegistrationBroker Broker { get; }

    /// <summary>Gets the declarations the suite seeds its sources through: no contract call registers one.</summary>
    protected abstract IPostSourceDeclarer Declarer { get; }

    /// <summary>Gets the clock the implementation stamps rows with.</summary>
    protected abstract TimeProvider Clock { get; }

    // ── Tenants ─────────────────────────────────────────────────────────────────────────────────────────────────────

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
        tenant.CreatedAtUtc.Should().BeCloseTo(Clock.GetUtcNow(), TimeSpan.FromMinutes(1));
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
    /// <param name="slug">The slug.</param>
    /// <param name="name">The name.</param>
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

    // ── API keys ────────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>An issued key returns its marked secret once; reads show the prefix and metadata only.</summary>
    [Fact]
    public async Task IssueApiKey_ShouldReturnTheSecretOnceAndKeepTheMetadata_WhenTheScopesAreTenantScopes()
    {
        var tenant = await TenantAsync();
        var expires = Clock.GetUtcNow().AddDays(30);

        var issued = Value(await Broker.IssueApiKeyAsync(tenant.Id, new ApiKeyIssue
        {
            Name = " events-service ",
            Scopes = [ScfdScopeConstants.PipelinesManage, ScfdScopeConstants.EventsRead],
            ExpiresAtUtc = expires,
        }));

        // Identity's factory may append check characters after the random part, so the shape is checked, not one length.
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
    [InlineData(ScfdScopeConstants.PostSourcesManage)]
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
            ExpiresAtUtc = Clock.GetUtcNow().AddMinutes(-1),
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

    // ── Sources ─────────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A web source is stored at the address it declares, unchanged, and ships with the permissive posture switches.</summary>
    [Fact]
    public async Task DeclarePostSource_ShouldStoreTheUrlAsGivenAndApplyPermissiveDefaults_WhenOnlyTheRequiredFieldsAreGiven()
    {

        var source = Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("https://www.mstar.uz/events?page=2") with { PostPublisherKey = await Declarer.PublisherKeyAsync("mstar_uz") },
        }));

        source.Should().Match<PostSourceModel>(model => model.Url.OriginalString == "https://www.mstar.uz/events?page=2"
            && model.Permission == PostSourcePermission.Open && model.IsAiAllowed
            && model.RobotsPolicyType == RobotsPolicyType.Obey
            && model.RetentionClass == PostSourceConstants.StandardRetentionClass && model.CheckPolicy == null && model.Status == PostSourceStatus.Active);
        Value(await Broker.GetPostSourceAsync(source.Id)).Should().BeEquivalentTo(source);
        Value(await Broker.ListPostSourcesAsync()).Should().ContainSingle(item => item.Id == source.Id);
    }

    /// <summary>A Telegram source is stored at <c>https://t.me/{username}</c> as declared, so a second source at the same address conflicts.</summary>
    [Fact]
    public async Task DeclarePostSource_ShouldConflict_WhenTheAddressExists()
    {

        var first = Value(await Declarer.DeclarePostSourceAsync(await PostSource(PostSourceSpecs.Telegram("@afishauz"), "@afishauz")));
        var second = await Declarer.DeclarePostSourceAsync(await PostSource(PostSourceSpecs.Telegram("https://t.me/afishauz"), "https://t.me/afishauz"));

        first.Url.OriginalString.Should().Be("https://t.me/afishauz");
        Error(second).Type.Should().Be(AppErrorType.Conflict);
    }

    /// <summary>An address is refused, never rewritten: another spelling of an address the registry would accept fails validation and stores nothing.</summary>
    [Fact]
    public async Task DeclarePostSource_ShouldFailValidation_WhenTheAddressIsNotInItsExactForm()
    {
        PostSourceSpec[] spellings =
        [
            PostSourceSpecs.Web("https://Voyage.uz/events"),
            PostSourceSpecs.Web("https://voyage.uz"),
            PostSourceSpecs.Web("https://voyage.uz:443/events"),
            PostSourceSpecs.Web("https://voyage.uz/events#top"),
            PostSourceSpecs.Web("https://voyage.uz/events list"),
            PostSourceSpecs.Telegram("https://t.me/s/afishauz"),
            PostSourceSpecs.Telegram("https://t.me/AfishaUz"),
            PostSourceSpecs.Telegram("https://t.me/afishauz/"),
            PostSourceSpecs.Telegram("https://t.me/afishauz?before=1"),
            PostSourceSpecs.Instagram("https://instagram.com/mstar.uz/"),
            PostSourceSpecs.Instagram("https://www.instagram.com/Mstar.uz/"),
            PostSourceSpecs.Instagram("https://www.instagram.com/mstar.uz"),
            PostSourceSpecs.Instagram("https://www.instagram.com/mstar.uz/?hl=en"),
        ];

        var before = Value(await Broker.ListPostSourcesAsync()).Count;

        foreach (var spec in spellings)
            Error(await Declarer.DeclarePostSourceAsync(await PostSource(spec, "spelling"))).Type.Should().Be(AppErrorType.Validation, spec.Url.OriginalString);

        Value(await Broker.ListPostSourcesAsync()).Should().HaveCount(before);
    }

    /// <summary>An unknown source is not found.</summary>
    [Fact]
    public async Task GetPostSource_ShouldReturnNotFound_WhenThePostSourceIsUnknown() =>
        Error(await Broker.GetPostSourceAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);

    /// <summary>A malformed address, retention class, check policy or capability policy, or a robots policy that
    /// ignores <c>robots.txt</c>, fails validation.</summary>
    [Fact]
    public async Task DeclarePostSource_ShouldFailValidation_WhenAFieldIsMalformed()
    {
        var valid = await PostSource("example.com");

        PostSourceRegistration[] malformed =
        [
            valid with { Spec = valid.Spec with { Url = new Uri("/events", UriKind.Relative) } },
            valid with { Spec = valid.Spec with { Url = new Uri("ftp://example.com/") } },
            valid with { Spec = PostSourceSpecs.Telegram("@a") },
            valid with { Spec = valid.Spec with { Name = new string('x', PostSourceConstants.MaxNameLength + 1) } },
            valid with { Spec = valid.Spec with { Type = (PostSourceType)int.MaxValue } },
            valid with { Spec = valid.Spec with { Url = null! } },
            valid with { RobotsPolicyType = RobotsPolicyType.Ignore },
            valid with { RetentionClass = "forever" },
            valid with { CheckPolicy = "hourly" },
            valid with { CapabilityPolicy = new CapabilityPolicy { Defaults = new StepCapabilityPolicy { Lane = "Lane One" } } },
            valid with { CapabilityPolicy = new CapabilityPolicy { Steps = new Dictionary<string, StepCapabilityPolicy> { ["detail"] = new() { MaxUsdPerMonth = -1 } } } },
            valid with { CapabilityPolicy = new CapabilityPolicy { Steps = new Dictionary<string, StepCapabilityPolicy> { ["has_underscore"] = new() } } },
        ];

        foreach (var registration in malformed)
            Error(await Declarer.DeclarePostSourceAsync(registration)).Type.Should().Be(AppErrorType.Validation, registration.ToString());
    }

    /// <summary>A source's posture switches, check policy and capability policy read back as registered.</summary>
    [Fact]
    public async Task DeclarePostSource_ShouldKeepThePostureAndCapabilityPolicy_WhenTheyAreGiven()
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

        var declaration = await PostSource("olx.uz", PostSourceReadMethod.Sitemap);
        var source = Value(await Declarer.DeclarePostSourceAsync(declaration with
        {
            Spec = declaration.Spec with { Name = "OLX" },
            Permission = PostSourcePermission.Restricted,
            IsAiAllowed = false,
            RetentionClass = "telegram",
            CheckPolicy = "web-direct",
            CapabilityPolicy = policy,
        }));

        source.Should().Match<PostSourceModel>(model => model.Permission == PostSourcePermission.Restricted && !model.IsAiAllowed
            && model.RobotsPolicyType == RobotsPolicyType.Obey && model.RetentionClass == "telegram" && model.CheckPolicy == "web-direct");
        source.CapabilityPolicy.Should().BeEquivalentTo(policy);
        source.Name.Should().Be("OLX");
        var stored = Value(await Broker.GetPostSourceAsync(source.Id));
        stored.Name.Should().Be(source.Name);
        stored.CapabilityPolicy.Should().BeEquivalentTo(policy);
    }

    // ── Pipelines ───────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A whole-site pipeline keys on <c>*</c>, starts active over an open source and reads back with its rows.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldStoreTheWholeSitePipelineWithItsSchedulesAndSteps_WhenThePostSourceIsOpen()
    {
        var source = await PostSourceAsync();
        var declaration = new PipelineDeclaration
        {
            
            PostSourceId = source.Id,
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
        var source = await PostSourceAsync();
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

    /// <summary>A pipeline over a restricted source waits for approval.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldWaitForApproval_WhenThePostSourceIsRestricted()
    {
        var source = await PostSourceAsync(PostSourcePermission.Restricted);

        Value(await Broker.DeclarePipelineAsync(Pipeline(source))).Status.Should().Be(PipelineStatus.PendingApproval);
    }

    /// <summary>A denied source fails validation.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldFailValidation_WhenThePostSourceCannotCarryThePipeline()
    {
        var denied = await PostSourceAsync(PostSourcePermission.Denied);

        Error(await Broker.DeclarePipelineAsync(Pipeline(denied))).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>An unknown source or pipeline is not found.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldReturnNotFound_WhenThePostSourceIsUnknown()
    {
        var source = await PostSourceAsync();

        Error(await Broker.DeclarePipelineAsync(Pipeline(source) with { PostSourceId = Guid.NewGuid() })).Type.Should().Be(AppErrorType.NotFound);
        Error(await Broker.GetPipelineAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>Malformed schedules, step overrides or limits fail validation.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldFailValidation_WhenSchedulesStepsOrLimitsAreMalformed()
    {
        var source = await PostSourceAsync();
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

    /// <summary>A Post FollowUp Capture row runs every 15 seconds with its batch, gap and parallel fetches, and a Post Preview Capture row walks its catalog and
    /// paces its requests; both read back as saved, while a Post FollowUp Capture every 14 seconds and a Post Preview Capture every 15 seconds are refused.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldSaveTunedStages_AndRefuseIntervalsUnderTheirKindsFloor()
    {
        var source = await PostSourceAsync();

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
        var source = await PostSourceAsync();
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
        updated.PostSourceId.Should().Be(original.PostSourceId);
        updated.Name.Should().Be("Saved filter");
        updated.Scope.Should().BeEquivalentTo(scope);
        updated.Schedules.Select(row => row.Id).Should().BeEquivalentTo(original.Schedules.Select(row => row.Id));
        updated.Schedules.Should().OnlyContain(row => !row.IsEnabled);
        updated.Schedules.Single(row => row.Type == WorkType.Capture).Cron.Should().Be("0 9 * * *");
        Value(await Broker.GetPipelineAsync(original.Id)).Should().BeEquivalentTo(updated);
    }

    /// <summary>A conflicting normalized URL cannot overwrite another saved filter.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldRejectDuplicateScopesAndLeaveOriginalUnchanged()
    {
        var source = await PostSourceAsync();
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
        var source = await PostSourceAsync();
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
        var source = await PostSourceAsync();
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

    // ── Post publishers and names ─────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Every source-layer string takes a value as long as its column and refuses a longer one.</summary>
    [Fact]
    public async Task DeclareAndUpdate_ShouldHoldEveryStringToItsColumnBound()
    {
        var host = $"bound-{Unique()}.example";
        var atLimit = new Uri($"https://{host}/".PadRight(PostSourceConstants.MaxUrlLength, 'p'));
        var spec = PostSourceSpecs.Web(host) with { Url = atLimit, PostPublisherKey = await Declarer.PublisherKeyAsync(host) };
        var source = Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration { Spec = spec }));
        source.Url.Should().Be(atLimit);
        Error(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = spec with { Url = new Uri(atLimit.AbsoluteUri + "p") },
        })).Type.Should().Be(AppErrorType.Validation);

        var sourceName = Unique().PadRight(RegistrationConstants.MaxNameLength, 'n');
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = sourceName })).Name.Should().Be(sourceName);
        Error(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = sourceName + "n" })).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A post source files under the publisher its specification's key names, whatever its handle; a key no publisher holds is
    /// refused and the refusal names the key.</summary>
    [Fact]
    public async Task DeclarePostSource_ShouldFileItUnderThePublisherItsKeyNames()
    {
        var host = $"bare-{Guid.NewGuid():N}.example";
        var site = Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web(host, PostSourceReadMethod.Sitemap) with { PostPublisherKey = await Declarer.PublisherKeyAsync(host) },
        }));
        Value(await Broker.ListPostPublishersAsync()).Single(publisher => publisher.Id == site.PostPublisherId)
            .Should().Match<PostPublisherModel>(publisher => publisher.Name == host.Replace('.', '_').Replace('-', '_'));

        var siteKey = Value(await Broker.ListPostPublishersAsync()).Single(publisher => publisher.Id == site.PostPublisherId).Key;
        var channel = "t" + Guid.NewGuid().ToString("N")[..12];
        var telegram = Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Telegram(channel) with { PostPublisherKey = siteKey },
        }));
        telegram.PostPublisherId.Should().Be(site.PostPublisherId, "the publisher a declaration names holds every post source filed under it");
        Value(await Broker.GetPostSourceAsync(telegram.Id)).PostPublisherId.Should().Be(site.PostPublisherId);

        var unknownKey = PostSourceKeys.PublisherKey($"unknown-{Unique()}");
        var unknown = Error(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web(host) with { PostPublisherKey = unknownKey },
        }));
        unknown.Type.Should().Be(AppErrorType.NotFound);
        unknown.Message.Should().Contain(unknownKey, "the refusal names the key no publisher holds");
        Value(await Broker.ListPostSourcesAsync()).Where(source => source.Url.IdnHost == host).Select(source => source.Id).Should().Equal(site.Id);
    }

    /// <summary>The publisher is resolved by the key alone: a key that names no declared publisher is refused though other publishers are
    /// declared, and one that names the second of two declared publishers files the post source under it.</summary>
    [Fact]
    public async Task DeclarePostSource_ShouldResolveThePublisherByItsKey_WhateverOtherPublishersExist()
    {
        var first = $"first-{Unique()}.example";
        var second = $"second-{Unique()}.example";
        var firstId = await Declarer.PublisherIdAsync(first);
        var secondKey = await Declarer.PublisherKeyAsync(second);
        var host = $"keyed-{Unique()}.example";

        var undeclared = Error(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration { Spec = PostSourceSpecs.Web(host) }));
        undeclared.Type.Should().Be(AppErrorType.NotFound);
        undeclared.Message.Should().Contain(PostSourceKeys.PublisherKey(host), "the refusal names the key the specification carries");
        Value(await Broker.ListPostSourcesAsync()).Should().NotContain(source => source.Key == PostSourceKeys.SourceKey(host));

        var filed = Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web(host) with { PostPublisherKey = secondKey },
        }));
        filed.PostPublisherId.Should().NotBe(firstId).And.Be(Value(await Broker.ListPostPublishersAsync()).Single(publisher => publisher.Key == secondKey).Id);
    }

    /// <summary>A post source whose specification names no publisher is refused: no publisher is derived from its handle.</summary>
    [Fact]
    public async Task DeclarePostSource_ShouldFail_WhenNoPublisherIsNamed()
    {
        var handle = $"unnamed-{Unique()}.example";

        var refused = Error(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web(handle) with { PostPublisherKey = string.Empty },
        }));

        refused.Type.Should().Be(AppErrorType.Validation);
        Value(await Broker.ListPostPublishersAsync()).Should().NotContain(publisher => publisher.Name == handle);
        Value(await Broker.ListPostSourcesAsync()).Should().NotContain(source => source.Key == PostSourceKeys.SourceKey(handle));
    }

    /// <summary>A source takes a display name and a publisher and keeps them when the update omits them; a blank name is refused
    /// and the stored name stays.</summary>
    [Fact]
    public async Task UpdatePostSource_ShouldSetAndKeepTheNameAndPublisher_AndRefuseAnEmptyName()
    {
        var source = await PostSourceAsync();
        var publisherId = (await PostSourceAsync()).PostPublisherId;
        publisherId.Should().NotBe(source.PostPublisherId, "each site files under its own publisher");

        var named = Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = " Afisha.uz ", PostPublisherId = publisherId }));

        named.Name.Should().Be("Afisha.uz");
        named.PostPublisherId.Should().Be(publisherId);
        named.Url.Should().Be(source.Url);
        Value(await Broker.GetPostSourceAsync(source.Id)).Should().BeEquivalentTo(named);
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate())).Should().BeEquivalentTo(named);

        Error(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = "" })).Type.Should().Be(AppErrorType.Validation);
        Value(await Broker.ListPostSourcesAsync()).Single(item => item.Id == source.Id)
            .Should().Match<PostSourceModel>(value => value.Name == "Afisha.uz" && value.PostPublisherId == publisherId);
    }

    /// <summary>The operator switches model access on and off; an update that omits it keeps the stored switch.</summary>
    [Fact]
    public async Task UpdatePostSource_ShouldSwitchModelAccess_AndKeepItWhenOmitted()
    {
        var source = await PostSourceAsync();

        var closed = Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { IsAiAllowed = false }));

        closed.IsAiAllowed.Should().BeFalse();
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = "Renamed" })).IsAiAllowed.Should().BeFalse();

        var opened = Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { IsAiAllowed = true }));

        opened.IsAiAllowed.Should().BeTrue();
        opened.Name.Should().Be("Renamed");
        Value(await Broker.GetPostSourceAsync(source.Id)).IsAiAllowed.Should().BeTrue();
    }

    /// <summary>The operator sets the model-processing mode; <c>isAiAllowed</c> reads true unless the mode is off, the older
    /// switch maps to auto or off, and an update whose two switches disagree is refused.</summary>
    [Fact]
    public async Task UpdatePostSource_ShouldSetTheModelProcessingMode_AndMapTheOlderSwitch()
    {
        var source = await PostSourceAsync();

        source.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Auto, "a declared post source starts with automatic processing");

        var manual = Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { ModelProcessingModeType = ModelProcessingModeType.Manual }));

        manual.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
        manual.IsAiAllowed.Should().BeTrue("a manual post source may still reach a model on an operator run");
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = "Kept" })).ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { IsAiAllowed = false })).ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { IsAiAllowed = true })).ModelProcessingModeType.Should().Be(ModelProcessingModeType.Auto);
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { ModelProcessingModeType = ModelProcessingModeType.Manual, IsAiAllowed = true }))
            .ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
        (await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { ModelProcessingModeType = ModelProcessingModeType.Manual, IsAiAllowed = false }))
            .Should().BeOfType<Result<PostSourceModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Validation);
        Value(await Broker.GetPostSourceAsync(source.Id)).ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);

        var registered = Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("manual.example", PostSourceReadMethod.Sitemap) with { PostPublisherKey = await Declarer.PublisherKeyAsync("manual.example") },
            ModelProcessingModeType = ModelProcessingModeType.Manual,
        }));

        registered.ModelProcessingModeType.Should().Be(ModelProcessingModeType.Manual);
        Value(await Declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("closed.example", PostSourceReadMethod.Sitemap) with { PostPublisherKey = await Declarer.PublisherKeyAsync("closed.example") },
            IsAiAllowed = false,
        })).ModelProcessingModeType.Should().Be(ModelProcessingModeType.Off);
    }

    /// <summary>An unknown publisher or source, or a long name, is refused.</summary>
    [Fact]
    public async Task UpdatePostSource_ShouldFail_WhenThePublisherOrPostSourceCannotTakeIt()
    {
        var source = await PostSourceAsync();

        Error(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { PostPublisherId = Guid.NewGuid() })).Type.Should().Be(AppErrorType.NotFound);
        Error(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = new string('n', RegistrationConstants.MaxNameLength + 1) }))
            .Type.Should().Be(AppErrorType.Validation);
        Error(await Broker.UpdatePostSourceAsync(Guid.NewGuid(), new PostSourceUpdate { Name = "Lost" })).Type.Should().Be(AppErrorType.NotFound);
        Value(await Broker.GetPostSourceAsync(source.Id)).Should().Match<PostSourceModel>(value => value.Name == source.Name && value.PostPublisherId == source.PostPublisherId);
    }

    /// <summary>The source master pause persists without changing its registered sections or their schedules.</summary>
    [Fact]
    public async Task UpdatePostSource_ShouldPreservePipelineChoices_WhenPausingAndResuming()
    {
        var source = await PostSourceAsync();
        var pipeline = Value(await Broker.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = source.Id,
            Schedules = [new() { Type = WorkType.PostFollowUpCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1), Stage = new() { BatchSize = 50 } }],
        }));

        var paused = Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { IsPaused = true }));

        paused.Status.Should().Be(PostSourceStatus.Paused);
        Value(await Broker.GetPostSourceAsync(source.Id)).Status.Should().Be(PostSourceStatus.Paused);
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = "Renamed" })).Status.Should().Be(PostSourceStatus.Paused);
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { IsPaused = true })).StateSinceUtc.Should().Be(paused.StateSinceUtc);
        Value(await Broker.GetPipelineAsync(pipeline.Id)).Should().BeEquivalentTo(pipeline);

        var resumed = Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { IsPaused = false }));

        resumed.Status.Should().Be(PostSourceStatus.Active);
        resumed.Permission.Should().Be(source.Permission);
        resumed.Name.Should().Be("Renamed");
        Value(await Broker.GetPipelineAsync(pipeline.Id)).Should().BeEquivalentTo(pipeline);
    }

    // ── Helpers ─────────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Returns twelve lowercase hex characters, unique per call.</summary>
    protected static string Unique() => Guid.NewGuid().ToString("N")[..12];

    /// <summary>Registers a fresh tenant.</summary>
    protected async Task<TenantModel> TenantAsync() =>
        Value(await Broker.RegisterTenantAsync(new TenantRegistration { Slug = $"tenant-{Unique()}", Name = "Tenant" }));

    /// <summary>Builds a minimal web source declaration under a publisher the host names.</summary>
    /// <param name="host">The site's host name.</param>
    /// <param name="readMethod">The way the site is read; a page by default.</param>
    protected Task<PostSourceRegistration> PostSource(string host, PostSourceReadMethod readMethod = PostSourceReadMethod.Page) =>
        PostSource(PostSourceSpecs.Web(host, readMethod), host);

    /// <summary>Builds a minimal source declaration under a publisher a name gives.</summary>
    /// <param name="spec">The source's specification.</param>
    /// <param name="publisher">The name the publisher is known by.</param>
    protected async Task<PostSourceRegistration> PostSource(PostSourceSpec spec, string publisher) => new()
    {
        Spec = spec with { PostPublisherKey = await Declarer.PublisherKeyAsync(publisher) },
    };

    /// <summary>Declares a fresh web source.</summary>
    /// <param name="permission">The source's permission.</param>
    protected async Task<PostSourceModel> PostSourceAsync(PostSourcePermission permission = PostSourcePermission.Open) =>
        Value(await Declarer.DeclarePostSourceAsync((await PostSource($"site-{Unique()}.example", PostSourceReadMethod.Sitemap)) with
        {
            Permission = permission,
        }));

    /// <summary>Builds a minimal pipeline declaration over a source.</summary>
    /// <param name="source">The source.</param>
    protected static PipelineDeclaration Pipeline(PostSourceModel source) =>
        new() { PostSourceId = source.Id };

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
