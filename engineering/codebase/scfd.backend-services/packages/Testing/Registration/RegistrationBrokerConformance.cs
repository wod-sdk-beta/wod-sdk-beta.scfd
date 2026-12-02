using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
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
        tenant.State.Should().Be(TenantState.Active);
        tenant.PlatformCredentialsAllowed.Should().BeFalse();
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
            && key.State == ApiKeyState.Active && key.RevokedAtUtc == null);
        issued.Key.Scopes.Should().BeEquivalentTo([ScfdScopeConstants.PipelinesManage, ScfdScopeConstants.EventsRead]);
        issued.Key.ExpiresAtUtc.Should().BeCloseTo(expires, TimeSpan.FromMilliseconds(1));
        Value(await Broker.GetApiKeyAsync(issued.Key.Id)).Should().BeEquivalentTo(issued.Key);
        Value(await Broker.ListApiKeysAsync(tenant.Id)).Should().ContainSingle().Which.Should().BeEquivalentTo(issued.Key);
    }

    /// <summary>A key grants tenant scopes only: no operator scope, no unknown scope, at least one.</summary>
    /// <param name="scopes">The comma-separated scopes asked for.</param>
    [Theory]
    [InlineData(ScfdScopeConstants.TenantsManage)]
    [InlineData(ScfdScopeConstants.SourcesManage)]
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

        revoked.State.Should().Be(ApiKeyState.Revoked);
        revoked.RevokedAtUtc.Should().NotBeNull();
        again.RevokedAtUtc.Should().Be(revoked.RevokedAtUtc);
        Value(await Broker.GetApiKeyAsync(issued.Key.Id)).State.Should().Be(ApiKeyState.Revoked);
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

    /// <summary>A web source keeps its host as handle and ships with the permissive posture switches.</summary>
    [Fact]
    public async Task RegisterSource_ShouldReduceAUrlToItsHostAndApplyPermissiveDefaults_WhenOnlyTheRequiredFieldsAreGiven()
    {

        var source = Value(await Broker.RegisterSourceAsync(new SourceRegistration
        {
            
            Family = SourceFamily.Structured,
            Handle = " https://WWW.Mstar.UZ/events?page=2 ",
            Coverage = SourceCoverage.Whole,
            Completeness = SourceCompleteness.Complete,
            Posture = SourcePosture.OwnFetch,
        }));

        source.Should().Match<SourceModel>(model => model.Handle == "www.mstar.uz"
            && model.Permission == SourcePermission.Open && model.AiAllowed && model.PoolShareable
            && model.RobotsPolicy == RobotsPolicy.Obey && model.ConsentBasis == ConsentBasis.None && model.Authority == SourceConstants.DefaultAuthority
            && model.RetentionClass == SourceConstants.StandardRetentionClass && model.CheckPolicy == null && model.State == SourceState.Active);
        Value(await Broker.GetSourceAsync(source.Id)).Should().BeEquivalentTo(source);
        Value(await Broker.ListSourcesAsync()).Should().ContainSingle(item => item.Id == source.Id);
    }

    /// <summary>A Telegram handle normalizes to <c>tg:{username}</c>, so two spellings of one channel conflict.</summary>
    [Fact]
    public async Task RegisterSource_ShouldConflict_WhenAnotherSpellingOfTheHandleExists()
    {

        var first = Value(await Broker.RegisterSourceAsync(Source(SourceFamily.Telegram, "@AfishaUz")));
        var second = await Broker.RegisterSourceAsync(Source(SourceFamily.Telegram, "https://t.me/s/afishauz"));

        first.Handle.Should().Be("tg:afishauz");
        Error(second).Type.Should().Be(AppErrorType.Conflict);
    }

    /// <summary>An unknown source is not found.</summary>
    [Fact]
    public async Task GetSource_ShouldReturnNotFound_WhenTheSourceIsUnknown() =>
        Error(await Broker.GetSourceAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);

    /// <summary>A malformed handle, authority, retention class, check policy or capability policy fails validation.</summary>
    [Fact]
    public async Task RegisterSource_ShouldFailValidation_WhenAFieldIsMalformed()
    {
        var valid = Source(SourceFamily.Page, "example.com");

        SourceRegistration[] malformed =
        [
            valid with { Handle = "not a host!" },
            valid with { Family = SourceFamily.Telegram, Handle = "@a" },
            valid with { Authority = 101 },
            valid with { RetentionClass = "forever" },
            valid with { CheckPolicy = "hourly" },
            valid with { CapabilityPolicy = new CapabilityPolicy { Defaults = new StepCapabilityPolicy { Lane = "Lane One" } } },
            valid with { CapabilityPolicy = new CapabilityPolicy { Steps = new Dictionary<string, StepCapabilityPolicy> { ["detail"] = new() { MaxUsdPerMonth = -1 } } } },
            valid with { CapabilityPolicy = new CapabilityPolicy { Steps = new Dictionary<string, StepCapabilityPolicy> { ["has_underscore"] = new() } } },
        ];

        foreach (var registration in malformed)
            Error(await Broker.RegisterSourceAsync(registration)).Type.Should().Be(AppErrorType.Validation, registration.ToString());
    }

    /// <summary>A source's posture switches, check policy and capability policy read back as registered.</summary>
    [Fact]
    public async Task RegisterSource_ShouldKeepThePostureAndCapabilityPolicy_WhenTheyAreGiven()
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

        var source = Value(await Broker.RegisterSourceAsync(Source(SourceFamily.Listing, "olx.uz") with
        {
            Coverage = SourceCoverage.Filtered,
            Completeness = SourceCompleteness.Window,
            Permission = SourcePermission.Restricted,
            AiAllowed = false,
            PoolShareable = false,
            RobotsPolicy = RobotsPolicy.Ignore,
            Authority = 80,
            RetentionClass = "telegram",
            CheckPolicy = "web-direct",
            CapabilityPolicy = policy,
        }));

        source.Should().Match<SourceModel>(model => model.Permission == SourcePermission.Restricted && !model.AiAllowed && !model.PoolShareable
            && model.RobotsPolicy == RobotsPolicy.Ignore && model.Authority == 80 && model.RetentionClass == "telegram" && model.CheckPolicy == "web-direct");
        source.CapabilityPolicy.Should().BeEquivalentTo(policy);
        Value(await Broker.GetSourceAsync(source.Id)).CapabilityPolicy.Should().BeEquivalentTo(policy);
    }

    // ── Pipelines ───────────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A whole-site pipeline keys on <c>*</c>, starts active over an open source and reads back with its rows.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldStoreTheWholeSitePipelineWithItsSchedulesAndSteps_WhenTheSourceIsOpen()
    {
        var source = await SourceAsync(SourceCoverage.Whole);
        var declaration = new PipelineDeclaration
        {
            
            SourceId = source.Id,
            Name = " mstar sweep ",
            Schedules =
            [
                new ScheduleDeclaration { Kind = WorkKind.PostPreviewCapture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1) },
                new ScheduleDeclaration
                {
                    Kind = WorkKind.Refresh, Mode = ScheduleMode.Cron, Cron = "0 2 * * 1",
                    Window = new ScheduleWindow { Start = new TimeOnly(1, 0), End = new TimeOnly(6, 0) },
                },
                new ScheduleDeclaration { Kind = WorkKind.Check, Mode = ScheduleMode.Manual, Enabled = false },
            ],
            Steps = new Dictionary<string, StepOverride>
            {
                ["contact"] = new() { Enabled = true, Lane = "contact", MaxUsdPerMonth = 5m },
            },
            Limits = new PipelineLimits { MaxRequests = 5000, MaxDuration = TimeSpan.FromHours(2) },
            Ai = AiMode.Gaps,
            Pinned = true,
        };

        var pipeline = Value(await Broker.DeclarePipelineAsync(declaration));

        pipeline.Should().Match<PipelineModel>(model => model.ScopeKey == PipelineConstants.WholeScopeKey && model.State == PipelineState.Active
            && model.PauseReason == null && model.Name == "mstar sweep" && model.Pinned && model.Ai == AiMode.Gaps);
        pipeline.Schedules.Select(schedule => schedule.Kind).Should().Equal(WorkKind.PostPreviewCapture, WorkKind.Refresh, WorkKind.Check);
        pipeline.Schedules[0].Every.Should().Be(TimeSpan.FromHours(1));
        pipeline.Schedules[1].Should().Match<ScheduleModel>(schedule => schedule.Cron == "0 2 * * 1"
            && schedule.TimeZone == PipelineConstants.DefaultTimeZone && schedule.Window!.End == new TimeOnly(6, 0));
        pipeline.Schedules[2].Enabled.Should().BeFalse();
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
        var source = await SourceAsync(SourceCoverage.Filtered);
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
    public async Task DeclarePipeline_ShouldWaitForApproval_WhenTheSourceIsRestricted()
    {
        var source = await SourceAsync(SourceCoverage.Whole, SourcePermission.Restricted);

        Value(await Broker.DeclarePipelineAsync(Pipeline(source))).State.Should().Be(PipelineState.PendingApproval);
    }

    /// <summary>A denied source or a filtered source without a scope fails validation.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldFailValidation_WhenTheSourceCannotCarryThePipeline()
    {
        var denied = await SourceAsync(SourceCoverage.Whole, SourcePermission.Denied);
        var filtered = await SourceAsync(SourceCoverage.Filtered);

        Error(await Broker.DeclarePipelineAsync(Pipeline(denied))).Type.Should().Be(AppErrorType.Validation);
        Error(await Broker.DeclarePipelineAsync(Pipeline(filtered))).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>An unknown source or pipeline is not found.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldReturnNotFound_WhenTheSourceIsUnknown()
    {
        var source = await SourceAsync(SourceCoverage.Whole);

        Error(await Broker.DeclarePipelineAsync(Pipeline(source) with { SourceId = Guid.NewGuid() })).Type.Should().Be(AppErrorType.NotFound);
        Error(await Broker.GetPipelineAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>Malformed schedules, step overrides or limits fail validation.</summary>
    [Fact]
    public async Task DeclarePipeline_ShouldFailValidation_WhenSchedulesStepsOrLimitsAreMalformed()
    {
        var source = await SourceAsync(SourceCoverage.Whole);
        var valid = Pipeline(source);

        ScheduleDeclaration Every(TimeSpan every) => new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = every };

        PipelineDeclaration[] malformed =
        [
            valid with { Schedules = [Every(TimeSpan.FromMinutes(1))] },
            valid with { Schedules = [new ScheduleDeclaration { Kind = WorkKind.Capture, Mode = ScheduleMode.Cron, Cron = "hourly" }] },
            valid with { Schedules = [Every(TimeSpan.FromHours(1)), Every(TimeSpan.FromHours(2))] },
            valid with { Schedules = [new ScheduleDeclaration { Kind = WorkKind.Sweep, Mode = ScheduleMode.Manual }] },
            valid with { Schedules = [Every(TimeSpan.FromHours(1)) with { TimeZone = "Mars/Olympus" }] },
            valid with { Schedules = [new ScheduleDeclaration { Kind = WorkKind.Check, Mode = ScheduleMode.Adaptive, Every = TimeSpan.FromHours(2), MaxEvery = TimeSpan.FromHours(1) }] },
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
        var source = await SourceAsync(SourceCoverage.Whole);

        ScheduleDeclaration PostFollowUpCapture(TimeSpan every) => new()
        {
            Kind = WorkKind.PostFollowUpCapture, Mode = ScheduleMode.Interval, Every = every,
            Stage = new() { BatchSize = 500, GapMs = 250, Parallel = 4 },
        };

        var postPreviewCapture = new ScheduleDeclaration
        {
            Kind = WorkKind.PostPreviewCapture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromMinutes(5),
            Stage = new() { BatchSize = 1, Walk = DiscoveryWalk.New, GapMs = 100 },
        };

        var declared = Value(await Broker.DeclarePipelineAsync(Pipeline(source) with { Schedules = [postPreviewCapture, PostFollowUpCapture(TimeSpan.FromSeconds(15))] }));

        var postFollowUpCapture = declared.Schedules.Single(row => row.Kind == WorkKind.PostFollowUpCapture);
        postFollowUpCapture.Every.Should().Be(TimeSpan.FromSeconds(15));
        postFollowUpCapture.Stage.Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 500, GapMs = 250, Parallel = 4 });
        declared.Schedules.Single(row => row.Kind == WorkKind.PostPreviewCapture).Stage
            .Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 1, Walk = DiscoveryWalk.New, GapMs = 100 });
        // A live scheduler may queue the 15-second row between reads, so its next due time is not compared.
        Value(await Broker.GetPipelineAsync(declared.Id)).Schedules
            .Should().BeEquivalentTo(declared.Schedules, options => options.Excluding(schedule => schedule.NextDueAtUtc));

        var elsewhere = Pipeline(source) with { Scope = new() { Url = $"https://{source.Handle}/other" } };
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

        updated.Schedules.Single(row => row.Kind == WorkKind.PostFollowUpCapture).Every.Should().Be(TimeSpan.FromSeconds(30));
        Value(await Broker.GetPipelineAsync(declared.Id)).Schedules.Single(row => row.Kind == WorkKind.PostFollowUpCapture).Stage
            .Should().BeEquivalentTo(new PipelineStageOptions { BatchSize = 500, GapMs = 250, Parallel = 4 });
    }

    /// <summary>Saved filters and cadence can change without replacing a pipeline or its schedule history.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldKeepIdentityAndDisableOmittedKinds()
    {
        var source = await SourceAsync(SourceCoverage.Whole);
        var original = Value(await Broker.DeclarePipelineAsync(Pipeline(source) with
        {
            Pinned = true,
            Schedules =
            [
                new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1) },
                new() { Kind = WorkKind.Check, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(6) },
            ],
        }));
        var scope = new PipelineScope
        {
            Url = $"https://{source.Handle}/search?q=fashion",
            Parameters = new Dictionary<string, string> { ["city"] = "Samarqand" },
        };
        var updated = Value(await Broker.UpdatePipelineAsync(original.Id, new PipelineUpdate
        {
            Name = " Saved filter ", Scope = scope,
            Schedules = [new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Cron, Cron = "0 9 * * *", TimeZone = "Asia/Tashkent", Enabled = false }],
        }));

        updated.Id.Should().Be(original.Id);
        updated.Pinned.Should().BeTrue();
        updated.SourceId.Should().Be(original.SourceId);
        updated.Name.Should().Be("Saved filter");
        updated.Scope.Should().BeEquivalentTo(scope);
        updated.Schedules.Select(row => row.Id).Should().BeEquivalentTo(original.Schedules.Select(row => row.Id));
        updated.Schedules.Should().OnlyContain(row => !row.Enabled);
        updated.Schedules.Single(row => row.Kind == WorkKind.Capture).Cron.Should().Be("0 9 * * *");
        Value(await Broker.GetPipelineAsync(original.Id)).Should().BeEquivalentTo(updated);
    }

    /// <summary>A conflicting normalized URL cannot overwrite another saved filter.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldRejectDuplicateScopesAndLeaveOriginalUnchanged()
    {
        var source = await SourceAsync(SourceCoverage.Whole);
        var original = Value(await Broker.DeclarePipelineAsync(Pipeline(source)));
        Value(await Broker.DeclarePipelineAsync(Pipeline(source) with { Scope = new() { Url = $"https://{source.Handle}/search?a=1&b=2" } }));

        Error(await Broker.UpdatePipelineAsync(original.Id, new PipelineUpdate
        {
            Scope = new() { Url = $"https://{source.Handle}/search?b=2&a=1" }, Schedules = [],
        })).Type.Should().Be(AppErrorType.Conflict);
        Value(await Broker.GetPipelineAsync(original.Id)).Should().BeEquivalentTo(original);
    }

    /// <summary>Invalid cadence cannot partially save a URL edit.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldRejectInvalidCadenceAndUnknownIdentifiers()
    {
        var source = await SourceAsync(SourceCoverage.Whole);
        var original = Value(await Broker.DeclarePipelineAsync(Pipeline(source)));
        var update = new PipelineUpdate
        {
            Scope = new() { Url = $"https://{source.Handle}/filtered" },
            Schedules = [new() { Kind = WorkKind.Capture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromMinutes(1) }],
        };
        Error(await Broker.UpdatePipelineAsync(original.Id, update)).Type.Should().Be(AppErrorType.Validation);
        Value(await Broker.GetPipelineAsync(original.Id)).Should().BeEquivalentTo(original);
        Error(await Broker.UpdatePipelineAsync(Guid.NewGuid(), update)).Type.Should().Be(AppErrorType.NotFound);
    }

    /// <summary>A stated maximum of pages replaces the stored one; omitted limits keep what is stored.</summary>
    [Fact]
    public async Task UpdatePipeline_ShouldSetMaxPagesAndKeepOtherLimits_WhenLimitsAreStated()
    {
        var source = await SourceAsync(SourceCoverage.Whole);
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

    // ── Source groups and names ─────────────────────────────────────────────────────────────────────────────────────

    /// <summary>A group's name is unique whatever its case, so declaring it again returns it.</summary>
    [Fact]
    public async Task DeclareSourceGroup_ShouldReturnTheSameGroup_WhenTheNameRepeatsInAnyCase()
    {
        var unique = Unique();
        var group = Value(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration
        {
            Name = $" Afisha {unique} ", Description = " Tashkent's listings ",
        }));
        var again = Value(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration { Name = $"AFISHA {unique}".ToUpperInvariant() }));

        group.Should().Match<SourceGroupModel>(value => value.Name == $"Afisha {unique}"
            && value.Description == "Tashkent's listings");
        again.Should().BeEquivalentTo(group);
        Value(await Broker.ListSourceGroupsAsync()).Should().ContainSingle(item => item.Id == group.Id).Which.Should().BeEquivalentTo(group);
    }

    /// <summary>A declaration sets the short name when it creates the group, fills it while the stored one is null and never
    /// replaces it; the name stays the identity and the group lists with its short name.</summary>
    [Fact]
    public async Task DeclareSourceGroup_ShouldSetTheShortNameOnCreationAndFillItOnlyWhileNull()
    {
        var unique = Unique();
        var created = Value(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration
        {
            Name = $"Afisha Uzbekistan {unique}", ShortName = " Afisha Uzb ",
        }));
        var replay = Value(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration
        {
            Name = $"AFISHA UZBEKISTAN {unique}".ToUpperInvariant(), ShortName = "Something else",
        }));
        var omitted = Value(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration { Name = $"afisha uzbekistan {unique}" }));
        var bare = Value(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration { Name = $"Uzexpocentre {unique}", ShortName = "  " }));
        var filled = Value(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration
        {
            Name = $"uzexpocentre {unique}", ShortName = "Uzexpo",
        }));

        created.Should().Match<SourceGroupModel>(value => value.Name == $"Afisha Uzbekistan {unique}" && value.ShortName == "Afisha Uzb");
        replay.Should().BeEquivalentTo(created);
        omitted.Should().BeEquivalentTo(created);
        bare.ShortName.Should().BeNull();
        filled.Should().Match<SourceGroupModel>(value => value.Id == bare.Id && value.Name == $"Uzexpocentre {unique}" && value.ShortName == "Uzexpo");
        Value(await Broker.ListSourceGroupsAsync()).Where(group => group.Name.EndsWith(unique, StringComparison.Ordinal)).Select(group => (group.Name, group.ShortName))
            .Should().Equal(($"Afisha Uzbekistan {unique}", "Afisha Uzb"), ($"Uzexpocentre {unique}", "Uzexpo"));
    }

    /// <summary>The operator sets, trims and clears a group's short name; its name and every other field stay.</summary>
    [Fact]
    public async Task UpdateSourceGroup_ShouldSetTrimAndClearTheShortName_AndKeepTheName()
    {
        var group = Value(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration
        {
            Name = "ANONS Uzbekistan " + Unique(), Description = "Directory",
        }));

        group.ShortName.Should().BeNull();

        var named = Value(await Broker.UpdateSourceGroupAsync(group.Id, new SourceGroupUpdate { ShortName = "  ANONS Uzb " }));

        named.Should().BeEquivalentTo(group with { ShortName = "ANONS Uzb" });
        Value(await Broker.ListSourceGroupsAsync()).Should().ContainSingle(item => item.Id == group.Id).Which.Should().BeEquivalentTo(named);
        Value(await Broker.UpdateSourceGroupAsync(group.Id, new SourceGroupUpdate { ShortName = new string('s', SourceConstants.MaxGroupShortNameLength) }))
            .ShortName.Should().HaveLength(SourceConstants.MaxGroupShortNameLength);

        Value(await Broker.UpdateSourceGroupAsync(group.Id, new SourceGroupUpdate { ShortName = "   " })).Should().BeEquivalentTo(group);
        Value(await Broker.UpdateSourceGroupAsync(group.Id, new SourceGroupUpdate { ShortName = "ANONS Uzb" })).ShortName.Should().Be("ANONS Uzb");
        Value(await Broker.UpdateSourceGroupAsync(group.Id, new SourceGroupUpdate { ShortName = null })).Should().BeEquivalentTo(group);
        Value(await Broker.ListSourceGroupsAsync()).Should().ContainSingle(item => item.Id == group.Id).Which.Should().BeEquivalentTo(group);
    }

    /// <summary>An unknown group or a short name over the limit is refused, and the stored short name stays.</summary>
    [Fact]
    public async Task UpdateSourceGroup_ShouldFail_WhenTheGroupIsUnknownOrTheShortNameTooLong()
    {
        var group = Value(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration
        {
            Name = "CAEx Uzbekistan " + Unique(), ShortName = "CAEx Uzb",
        }));

        Error(await Broker.UpdateSourceGroupAsync(Guid.NewGuid(), new SourceGroupUpdate { ShortName = "Lost" })).Type.Should().Be(AppErrorType.NotFound);
        Error(await Broker.UpdateSourceGroupAsync(group.Id, new SourceGroupUpdate { ShortName = new string('s', SourceConstants.MaxGroupShortNameLength + 1) }))
            .Type.Should().Be(AppErrorType.Validation);
        Error(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration
        {
            Name = "Long short name", ShortName = new string('s', SourceConstants.MaxGroupShortNameLength + 1),
        })).Type.Should().Be(AppErrorType.Validation);
        Value(await Broker.ListSourceGroupsAsync()).Should().ContainSingle(item => item.Id == group.Id).Which.Should().BeEquivalentTo(group);
    }

    /// <summary>A blank name or a long description is refused.</summary>
    [Fact]
    public async Task DeclareSourceGroup_ShouldFail_WhenTheGroupIsMalformed()
    {

        Error(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration { Name = "  " }))
            .Type.Should().Be(AppErrorType.Validation);
        Error(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration
        {
            Name = "Long", Description = new string('d', SourceConstants.MaxGroupDescriptionLength + 1),
        })).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A source takes a display name and a group, keeps them when the update omits them, and loses them when
    /// cleared.</summary>
    [Fact]
    public async Task UpdateSource_ShouldSetKeepAndClearTheNameAndGroup()
    {
        var source = await SourceAsync(SourceCoverage.Whole);
        var group = Value(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration { Name = "Publisher " + Unique() }));

        var named = Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { Name = " Afisha.uz ", GroupId = group.Id }));

        named.Name.Should().Be("Afisha.uz");
        named.GroupId.Should().Be(group.Id);
        named.Handle.Should().Be(source.Handle);
        Value(await Broker.GetSourceAsync(source.Id)).Should().BeEquivalentTo(named);
        Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate())).Should().BeEquivalentTo(named);

        var ungrouped = Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { ClearGroup = true }));

        ungrouped.GroupId.Should().BeNull();
        ungrouped.Name.Should().Be("Afisha.uz");
        Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { Name = "" })).Name.Should().BeNull();
        Value(await Broker.ListSourcesAsync()).Single(item => item.Id == source.Id).Should().Match<SourceModel>(value => value.Name == null && value.GroupId == null);
    }

    /// <summary>The operator switches model access on and off; an update that omits it keeps the stored switch.</summary>
    [Fact]
    public async Task UpdateSource_ShouldSwitchModelAccess_AndKeepItWhenOmitted()
    {
        var source = await SourceAsync(SourceCoverage.Whole);

        var closed = Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { AiAllowed = false }));

        closed.AiAllowed.Should().BeFalse();
        Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { Name = "Renamed" })).AiAllowed.Should().BeFalse();

        var opened = Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { AiAllowed = true }));

        opened.AiAllowed.Should().BeTrue();
        opened.Name.Should().Be("Renamed");
        Value(await Broker.GetSourceAsync(source.Id)).AiAllowed.Should().BeTrue();
    }

    /// <summary>The operator sets the model-processing mode; <c>aiAllowed</c> reads true unless the mode is off, the older
    /// switch maps to auto or off, and an update whose two switches disagree is refused.</summary>
    [Fact]
    public async Task UpdateSource_ShouldSetTheModelProcessingMode_AndMapTheOlderSwitch()
    {
        var source = await SourceAsync(SourceCoverage.Whole);

        source.ModelProcessing.Should().Be(ModelProcessingMode.Auto, "a source registers with automatic processing by default");

        var manual = Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { ModelProcessing = ModelProcessingMode.Manual }));

        manual.ModelProcessing.Should().Be(ModelProcessingMode.Manual);
        manual.AiAllowed.Should().BeTrue("a manual source may still reach a model on an operator run");
        Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { Name = "Kept" })).ModelProcessing.Should().Be(ModelProcessingMode.Manual);
        Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { AiAllowed = false })).ModelProcessing.Should().Be(ModelProcessingMode.Off);
        Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { AiAllowed = true })).ModelProcessing.Should().Be(ModelProcessingMode.Auto);
        Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { ModelProcessing = ModelProcessingMode.Manual, AiAllowed = true }))
            .ModelProcessing.Should().Be(ModelProcessingMode.Manual);
        (await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { ModelProcessing = ModelProcessingMode.Manual, AiAllowed = false }))
            .Should().BeOfType<Result<SourceModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Validation);
        Value(await Broker.GetSourceAsync(source.Id)).ModelProcessing.Should().Be(ModelProcessingMode.Manual);

        var registered = Value(await Broker.RegisterSourceAsync(new SourceRegistration
        {
            Family = SourceFamily.Site, Handle = "manual.example", Coverage = SourceCoverage.Whole,
            Completeness = SourceCompleteness.Complete, Posture = SourcePosture.OwnFetch, ModelProcessing = ModelProcessingMode.Manual,
        }));

        registered.ModelProcessing.Should().Be(ModelProcessingMode.Manual);
        Value(await Broker.RegisterSourceAsync(new SourceRegistration
        {
            Family = SourceFamily.Site, Handle = "closed.example", Coverage = SourceCoverage.Whole,
            Completeness = SourceCompleteness.Complete, Posture = SourcePosture.OwnFetch, AiAllowed = false,
        })).ModelProcessing.Should().Be(ModelProcessingMode.Off);
    }

    /// <summary>An unknown group or source, or a group set and cleared at once, is refused.</summary>
    [Fact]
    public async Task UpdateSource_ShouldFail_WhenTheGroupOrSourceCannotTakeIt()
    {
        var source = await SourceAsync(SourceCoverage.Whole);
        var own = Value(await Broker.DeclareSourceGroupAsync(new SourceGroupDeclaration { Name = "Own" }));

        Error(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { GroupId = Guid.NewGuid() })).Type.Should().Be(AppErrorType.NotFound);
        Error(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { GroupId = own.Id, ClearGroup = true })).Type.Should().Be(AppErrorType.Validation);
        Error(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { Name = new string('n', RegistrationConstants.MaxNameLength + 1) }))
            .Type.Should().Be(AppErrorType.Validation);
        Error(await Broker.UpdateSourceAsync(Guid.NewGuid(), new SourceUpdate { Name = "Lost" })).Type.Should().Be(AppErrorType.NotFound);
        Value(await Broker.GetSourceAsync(source.Id)).Should().Match<SourceModel>(value => value.Name == null && value.GroupId == null);
    }

    /// <summary>The source master pause persists without changing its registered sections or their schedules.</summary>
    [Fact]
    public async Task UpdateSource_ShouldPreservePipelineChoices_WhenPausingAndResuming()
    {
        var source = await SourceAsync(SourceCoverage.Whole);
        var pipeline = Value(await Broker.DeclarePipelineAsync(new PipelineDeclaration
        {
            SourceId = source.Id,
            Schedules = [new() { Kind = WorkKind.PostFollowUpCapture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1), Stage = new() { BatchSize = 50 } }],
        }));

        var paused = Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { Paused = true }));

        paused.State.Should().Be(SourceState.Paused);
        Value(await Broker.GetSourceAsync(source.Id)).State.Should().Be(SourceState.Paused);
        Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { Name = "Renamed" })).State.Should().Be(SourceState.Paused);
        Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { Paused = true })).StateSinceUtc.Should().Be(paused.StateSinceUtc);
        Value(await Broker.GetPipelineAsync(pipeline.Id)).Should().BeEquivalentTo(pipeline);

        var resumed = Value(await Broker.UpdateSourceAsync(source.Id, new SourceUpdate { Paused = false }));

        resumed.State.Should().Be(SourceState.Active);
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

    /// <summary>Builds a minimal source registration.</summary>
    /// <param name="family">The family.</param>
    /// <param name="handle">The handle.</param>
    protected static SourceRegistration Source(SourceFamily family, string handle) => new()
    {
        
        Family = family,
        Handle = handle,
        Coverage = SourceCoverage.Whole,
        Completeness = SourceCompleteness.Complete,
        Posture = SourcePosture.OwnFetch,
    };

    /// <summary>Registers a fresh web source.</summary>
    /// <param name="coverage">The source's coverage.</param>
    /// <param name="permission">The source's permission.</param>
    protected async Task<SourceModel> SourceAsync(SourceCoverage coverage, SourcePermission permission = SourcePermission.Open) =>
        Value(await Broker.RegisterSourceAsync(Source(SourceFamily.Site, $"site-{Unique()}.example") with
        {
            Coverage = coverage,
            Permission = permission,
        }));

    /// <summary>Builds a minimal pipeline declaration over a source.</summary>
    /// <param name="source">The source.</param>
    protected static PipelineDeclaration Pipeline(SourceModel source) =>
        new() { SourceId = source.Id };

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
