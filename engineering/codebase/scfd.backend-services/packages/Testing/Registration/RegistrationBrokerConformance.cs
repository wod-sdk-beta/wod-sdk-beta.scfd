using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Sources.PostPublishers.Models;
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
    public async Task RegisterPostSource_ShouldReduceAUrlToItsHostAndApplyPermissiveDefaults_WhenOnlyTheRequiredFieldsAreGiven()
    {

        var source = Value(await Broker.RegisterPostSourceAsync(new PostSourceRegistration
        {
            
            Family = PostSourceFamily.Structured,
            Handle = " https://WWW.Mstar.UZ/events?page=2 ",
            Posture = PostSourcePosture.OwnFetch,
        }));

        source.Should().Match<PostSourceModel>(model => model.Handle == "www.mstar.uz"
            && model.Permission == PostSourcePermission.Open && model.AiAllowed
            && model.RobotsPolicy == RobotsPolicy.Obey && model.Authority == PostSourceConstants.DefaultAuthority
            && model.RetentionClass == PostSourceConstants.StandardRetentionClass && model.CheckPolicy == null && model.State == PostSourceState.Active);
        Value(await Broker.GetPostSourceAsync(source.Id)).Should().BeEquivalentTo(source);
        Value(await Broker.ListPostSourcesAsync()).Should().ContainSingle(item => item.Id == source.Id);
    }

    /// <summary>A Telegram handle normalizes to <c>tg:{username}</c>, so two spellings of one channel conflict.</summary>
    [Fact]
    public async Task RegisterPostSource_ShouldConflict_WhenAnotherSpellingOfTheHandleExists()
    {

        var first = Value(await Broker.RegisterPostSourceAsync(PostSource(PostSourceFamily.Telegram, "@AfishaUz")));
        var second = await Broker.RegisterPostSourceAsync(PostSource(PostSourceFamily.Telegram, "https://t.me/s/afishauz"));

        first.Handle.Should().Be("tg:afishauz");
        Error(second).Type.Should().Be(AppErrorType.Conflict);
    }

    /// <summary>An unknown source is not found.</summary>
    [Fact]
    public async Task GetPostSource_ShouldReturnNotFound_WhenThePostSourceIsUnknown() =>
        Error(await Broker.GetPostSourceAsync(Guid.NewGuid())).Type.Should().Be(AppErrorType.NotFound);

    /// <summary>A malformed handle, authority, retention class, check policy or capability policy fails validation.</summary>
    [Fact]
    public async Task RegisterPostSource_ShouldFailValidation_WhenAFieldIsMalformed()
    {
        var valid = PostSource(PostSourceFamily.Page, "example.com");

        PostSourceRegistration[] malformed =
        [
            valid with { Handle = "not a host!" },
            valid with { Family = PostSourceFamily.Telegram, Handle = "@a" },
            valid with { Authority = 101 },
            valid with { RetentionClass = "forever" },
            valid with { CheckPolicy = "hourly" },
            valid with { CapabilityPolicy = new CapabilityPolicy { Defaults = new StepCapabilityPolicy { Lane = "Lane One" } } },
            valid with { CapabilityPolicy = new CapabilityPolicy { Steps = new Dictionary<string, StepCapabilityPolicy> { ["detail"] = new() { MaxUsdPerMonth = -1 } } } },
            valid with { CapabilityPolicy = new CapabilityPolicy { Steps = new Dictionary<string, StepCapabilityPolicy> { ["has_underscore"] = new() } } },
        ];

        foreach (var registration in malformed)
            Error(await Broker.RegisterPostSourceAsync(registration)).Type.Should().Be(AppErrorType.Validation, registration.ToString());
    }

    /// <summary>A source's posture switches, check policy and capability policy read back as registered.</summary>
    [Fact]
    public async Task RegisterPostSource_ShouldKeepThePostureAndCapabilityPolicy_WhenTheyAreGiven()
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

        var source = Value(await Broker.RegisterPostSourceAsync(PostSource(PostSourceFamily.Listing, "olx.uz") with
        {
            Permission = PostSourcePermission.Restricted,
            AiAllowed = false,
            RobotsPolicy = RobotsPolicy.Ignore,
            Authority = 80,
            RetentionClass = "telegram",
            CheckPolicy = "web-direct",
            CapabilityPolicy = policy,
        }));

        source.Should().Match<PostSourceModel>(model => model.Permission == PostSourcePermission.Restricted && !model.AiAllowed
            && model.RobotsPolicy == RobotsPolicy.Ignore && model.Authority == 80 && model.RetentionClass == "telegram" && model.CheckPolicy == "web-direct");
        source.CapabilityPolicy.Should().BeEquivalentTo(policy);
        Value(await Broker.GetPostSourceAsync(source.Id)).CapabilityPolicy.Should().BeEquivalentTo(policy);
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

        Value(await Broker.DeclarePipelineAsync(Pipeline(source))).State.Should().Be(PipelineState.PendingApproval);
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
        var source = await PostSourceAsync();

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
        var source = await PostSourceAsync();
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
        updated.PostSourceId.Should().Be(original.PostSourceId);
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
        var source = await PostSourceAsync();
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
        var source = await PostSourceAsync();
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

    /// <summary>A publisher's name is unique whatever its case, so declaring it again returns it.</summary>
    [Fact]
    public async Task DeclarePostPublisher_ShouldReturnTheSamePublisher_WhenTheNameRepeatsInAnyCase()
    {
        var unique = Unique();
        var publisher = Value(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec
        {
            Key = $"afisha_{unique}", Name = $" Afisha {unique} ", Description = " Tashkent's listings ",
        }));
        var again = Value(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec
        {
            Key = $"other_{unique}", Name = $"AFISHA {unique}".ToUpperInvariant(),
            Description = null,
        }));

        publisher.Should().Match<PostPublisherModel>(value => value.Name == $"Afisha {unique}"
            && value.Description == "Tashkent's listings" && value.IsDeclared && value.UpdatedAt == value.CreatedAt);
        again.Should().BeEquivalentTo(publisher);
        Value(await Broker.ListPostPublishersAsync()).Should().ContainSingle(item => item.Id == publisher.Id).Which.Should().BeEquivalentTo(publisher);
    }

    /// <summary>A declaration without a key, or with a blank one, is refused and declares nothing.</summary>
    [Fact]
    public async Task DeclarePostPublisher_ShouldFail_WhenTheKeyIsMissingOrBlank()
    {
        var name = "Keyless " + Unique();

        foreach (var key in new[] { null, string.Empty, " " })
            Error(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec { Key = key!, Name = name, Description = null }))
                .Type.Should().Be(AppErrorType.Validation);
        Value(await Broker.ListPostPublishersAsync()).Should().NotContain(publisher => publisher.Name == name);
    }

    /// <summary>A stated key identifies the publisher: declaring it again returns its holder under any name, and a taken
    /// name still returns the publisher that holds it.</summary>
    [Fact]
    public async Task DeclarePostPublisher_ShouldReturnTheHolder_WhenTheKeyOrTheNameIsTaken()
    {
        var unique = Unique();
        var publisher = Value(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec { Key = $" KEYED_{unique} ", Name = $"Keyed {unique}x", Description = null }));

        var byKey = Value(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec { Key = publisher.Key, Name = $"Renamed {unique}", Description = null }));
        var byName = Value(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec { Key = $"free_{unique}", Name = publisher.Name, Description = null }));

        publisher.Key.Should().Be($"keyed_{unique}");
        byKey.Should().BeEquivalentTo(publisher);
        byName.Should().BeEquivalentTo(publisher);
        Value(await Broker.ListPostPublishersAsync()).Should().ContainSingle(item => item.Key == publisher.Key).Which.Id.Should().Be(publisher.Id);
    }

    /// <summary>A blank name, a key that is not lowercase snake_case or is too long, or a long description is refused.</summary>
    [Fact]
    public async Task DeclarePostPublisher_ShouldFail_WhenThePublisherIsMalformed()
    {

        Error(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec { Key = "blank_name", Name = "  ", Description = null }))
            .Type.Should().Be(AppErrorType.Validation);
        Error(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec
        {
            Key = "long_description", Name = "Long", Description = new string('d', PostPublisherConstants.MaxDescriptionLength + 1),
        })).Type.Should().Be(AppErrorType.Validation);
        foreach (var key in new[] { "ocharo.afisha", "two words", "afisha-uz", "ocharo/afisha", "_afisha", "afisha_", "afisha__uz", new string('k', PostPublisherConstants.MaxKeyLength + 1) })
            Error(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec { Name = "Malformed " + Unique(), Key = key, Description = null }))
                .Type.Should().Be(AppErrorType.Validation, key);
    }

    /// <summary>Every source-layer string takes a value as long as its column and refuses a longer one.</summary>
    [Fact]
    public async Task RegisterAndDeclare_ShouldHoldEveryStringToItsColumnBound()
    {
        var handle = Unique().PadRight(PostSourceConstants.MaxHandleLength, 'h');
        var source = Value(await Broker.RegisterPostSourceAsync(PostSource(PostSourceFamily.X, handle)));
        source.Handle.Should().Be(handle);
        Error(await Broker.RegisterPostSourceAsync(PostSource(PostSourceFamily.X, handle + "h"))).Type.Should().Be(AppErrorType.Validation);

        var name = Unique().PadRight(PostPublisherConstants.MaxNameLength, 'n');
        var description = new string('d', PostPublisherConstants.MaxDescriptionLength);
        var key = Unique().PadRight(PostPublisherConstants.MaxKeyLength, 'k');
        var publisher = Value(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec { Key = key, Name = name, Description = description }));
        (publisher.Key, publisher.Name, publisher.Description).Should().Be((key, name, description));
        Error(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec { Key = "over_" + Unique(), Name = name + "n", Description = null }))
            .Type.Should().Be(AppErrorType.Validation);

        var sourceName = Unique().PadRight(RegistrationConstants.MaxNameLength, 'n');
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = sourceName })).Name.Should().Be(sourceName);
        Error(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = sourceName + "n" })).Type.Should().Be(AppErrorType.Validation);
    }

    /// <summary>A source that names no publisher takes its site's, one per handle: the handle is the name and its snake_case form
    /// the key. A named publisher is kept, and an unknown one refused.</summary>
    [Fact]
    public async Task RegisterPostSource_ShouldFileItUnderTheNamedPublisher_ElseItsSite()
    {
        var host = $"bare-{Guid.NewGuid():N}.example";
        var site = Value(await Broker.RegisterPostSourceAsync(new PostSourceRegistration
        {
            Family = PostSourceFamily.Site, Handle = host, Posture = PostSourcePosture.OwnFetch,
        }));
        var feed = Value(await Broker.RegisterPostSourceAsync(new PostSourceRegistration
        {
            Family = PostSourceFamily.Feed, Handle = $"https://{host}/rss.xml", Posture = PostSourcePosture.OwnFetch,
        }));

        feed.PostPublisherId.Should().Be(site.PostPublisherId, "one site is one publisher");
        Value(await Broker.ListPostPublishersAsync()).Single(publisher => publisher.Id == site.PostPublisherId)
            .Should().Match<PostPublisherModel>(publisher => publisher.Name == host && publisher.Key == host.Replace('.', '_').Replace('-', '_'));

        var channel = "t" + Guid.NewGuid().ToString("N")[..12];
        var telegram = Value(await Broker.RegisterPostSourceAsync(new PostSourceRegistration
        {
            Family = PostSourceFamily.Telegram, Handle = channel, Posture = PostSourcePosture.OwnFetch,
        }));
        Value(await Broker.ListPostPublishersAsync()).Single(publisher => publisher.Id == telegram.PostPublisherId)
            .Should().Match<PostPublisherModel>(publisher => publisher.Name == "tg:" + channel && publisher.Key == "tg_" + channel);

        var named = Value(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec { Key = "named_" + Unique(), Name = "Named " + Unique(), Description = null }));
        var filed = Value(await Broker.RegisterPostSourceAsync(new PostSourceRegistration
        {
            Family = PostSourceFamily.Page, Handle = host, Posture = PostSourcePosture.OwnFetch, PostPublisherId = named.Id,
        }));
        filed.PostPublisherId.Should().Be(named.Id);
        Value(await Broker.GetPostSourceAsync(filed.Id)).PostPublisherId.Should().Be(named.Id);

        Error(await Broker.RegisterPostSourceAsync(new PostSourceRegistration
        {
            Family = PostSourceFamily.Render, Handle = host, Posture = PostSourcePosture.OwnFetch, PostPublisherId = Guid.NewGuid(),
        })).Type.Should().Be(AppErrorType.NotFound);
        Value(await Broker.ListPostSourcesAsync()).Should().NotContain(source => source.Family == PostSourceFamily.Render && source.Handle == host);
    }

    /// <summary>A handle with no a–z or 0–9 gives its site no key, so the registration is refused until it names a
    /// publisher.</summary>
    [Fact]
    public async Task RegisterPostSource_ShouldFail_WhenTheHandleKeysNoPublisherAndNoneIsNamed()
    {
        // Unique, and Cyrillic throughout: each hex digit becomes one of the first sixteen letters.
        var handle = string.Concat(Unique().Select(digit => (char)('а' + Convert.ToInt32(digit.ToString(), 16))));

        var refused = Error(await Broker.RegisterPostSourceAsync(PostSource(PostSourceFamily.X, handle)));

        refused.Type.Should().Be(AppErrorType.Validation);
        refused.Message.Should().Contain("an operator must name the publisher");
        Value(await Broker.ListPostPublishersAsync()).Should().NotContain(publisher => publisher.Name == handle);
        Value(await Broker.ListPostSourcesAsync()).Should().NotContain(source => source.Handle == handle);

        var named = Value(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec { Key = "named_" + Unique(), Name = "Named " + Unique(), Description = null }));
        Value(await Broker.RegisterPostSourceAsync(PostSource(PostSourceFamily.X, handle) with { PostPublisherId = named.Id }))
            .PostPublisherId.Should().Be(named.Id);
    }

    /// <summary>A source takes a display name and a publisher and keeps them when the update omits them; a blank name clears
    /// the name, and the publisher stays.</summary>
    [Fact]
    public async Task UpdatePostSource_ShouldSetAndKeepTheNameAndPublisher_AndClearOnlyTheName()
    {
        var source = await PostSourceAsync();
        var publisher = Value(await Broker.DeclarePostPublisherAsync(new PostPublisherSpec { Key = "publisher_" + Unique(), Name = "Publisher " + Unique(), Description = null }));

        var named = Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = " Afisha.uz ", PostPublisherId = publisher.Id }));

        named.Name.Should().Be("Afisha.uz");
        named.PostPublisherId.Should().Be(publisher.Id);
        named.Handle.Should().Be(source.Handle);
        Value(await Broker.GetPostSourceAsync(source.Id)).Should().BeEquivalentTo(named);
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate())).Should().BeEquivalentTo(named);

        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = "" })).Name.Should().BeNull();
        Value(await Broker.ListPostSourcesAsync()).Single(item => item.Id == source.Id)
            .Should().Match<PostSourceModel>(value => value.Name == null && value.PostPublisherId == publisher.Id);
    }

    /// <summary>The operator switches model access on and off; an update that omits it keeps the stored switch.</summary>
    [Fact]
    public async Task UpdatePostSource_ShouldSwitchModelAccess_AndKeepItWhenOmitted()
    {
        var source = await PostSourceAsync();

        var closed = Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { AiAllowed = false }));

        closed.AiAllowed.Should().BeFalse();
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = "Renamed" })).AiAllowed.Should().BeFalse();

        var opened = Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { AiAllowed = true }));

        opened.AiAllowed.Should().BeTrue();
        opened.Name.Should().Be("Renamed");
        Value(await Broker.GetPostSourceAsync(source.Id)).AiAllowed.Should().BeTrue();
    }

    /// <summary>The operator sets the model-processing mode; <c>aiAllowed</c> reads true unless the mode is off, the older
    /// switch maps to auto or off, and an update whose two switches disagree is refused.</summary>
    [Fact]
    public async Task UpdatePostSource_ShouldSetTheModelProcessingMode_AndMapTheOlderSwitch()
    {
        var source = await PostSourceAsync();

        source.ModelProcessing.Should().Be(ModelProcessingMode.Auto, "a source registers with automatic processing by default");

        var manual = Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { ModelProcessing = ModelProcessingMode.Manual }));

        manual.ModelProcessing.Should().Be(ModelProcessingMode.Manual);
        manual.AiAllowed.Should().BeTrue("a manual source may still reach a model on an operator run");
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = "Kept" })).ModelProcessing.Should().Be(ModelProcessingMode.Manual);
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { AiAllowed = false })).ModelProcessing.Should().Be(ModelProcessingMode.Off);
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { AiAllowed = true })).ModelProcessing.Should().Be(ModelProcessingMode.Auto);
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { ModelProcessing = ModelProcessingMode.Manual, AiAllowed = true }))
            .ModelProcessing.Should().Be(ModelProcessingMode.Manual);
        (await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { ModelProcessing = ModelProcessingMode.Manual, AiAllowed = false }))
            .Should().BeOfType<Result<PostSourceModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Validation);
        Value(await Broker.GetPostSourceAsync(source.Id)).ModelProcessing.Should().Be(ModelProcessingMode.Manual);

        var registered = Value(await Broker.RegisterPostSourceAsync(new PostSourceRegistration
        {
            Family = PostSourceFamily.Site, Handle = "manual.example",
            Posture = PostSourcePosture.OwnFetch, ModelProcessing = ModelProcessingMode.Manual,
        }));

        registered.ModelProcessing.Should().Be(ModelProcessingMode.Manual);
        Value(await Broker.RegisterPostSourceAsync(new PostSourceRegistration
        {
            Family = PostSourceFamily.Site, Handle = "closed.example",
            Posture = PostSourcePosture.OwnFetch, AiAllowed = false,
        })).ModelProcessing.Should().Be(ModelProcessingMode.Off);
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
        Value(await Broker.GetPostSourceAsync(source.Id)).Should().Match<PostSourceModel>(value => value.Name == null && value.PostPublisherId == source.PostPublisherId);
    }

    /// <summary>The source master pause persists without changing its registered sections or their schedules.</summary>
    [Fact]
    public async Task UpdatePostSource_ShouldPreservePipelineChoices_WhenPausingAndResuming()
    {
        var source = await PostSourceAsync();
        var pipeline = Value(await Broker.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = source.Id,
            Schedules = [new() { Kind = WorkKind.PostFollowUpCapture, Mode = ScheduleMode.Interval, Every = TimeSpan.FromHours(1), Stage = new() { BatchSize = 50 } }],
        }));

        var paused = Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Paused = true }));

        paused.State.Should().Be(PostSourceState.Paused);
        Value(await Broker.GetPostSourceAsync(source.Id)).State.Should().Be(PostSourceState.Paused);
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = "Renamed" })).State.Should().Be(PostSourceState.Paused);
        Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Paused = true })).StateSinceUtc.Should().Be(paused.StateSinceUtc);
        Value(await Broker.GetPipelineAsync(pipeline.Id)).Should().BeEquivalentTo(pipeline);

        var resumed = Value(await Broker.UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Paused = false }));

        resumed.State.Should().Be(PostSourceState.Active);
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
    protected static PostSourceRegistration PostSource(PostSourceFamily family, string handle) => new()
    {
        
        Family = family,
        Handle = handle,
        Posture = PostSourcePosture.OwnFetch,
    };

    /// <summary>Registers a fresh web source.</summary>
    /// <param name="permission">The source's permission.</param>
    protected async Task<PostSourceModel> PostSourceAsync(PostSourcePermission permission = PostSourcePermission.Open) =>
        Value(await Broker.RegisterPostSourceAsync(PostSource(PostSourceFamily.Site, $"site-{Unique()}.example") with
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
