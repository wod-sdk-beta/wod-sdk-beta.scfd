using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Catalog;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Identity.ApiKeys;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace Scfd.Tests.Integration.Registration;

/// <summary>The registry over a real store: the rows the schema's constraints accept, and the key store core's scheme
/// reads.</summary>
public sealed class ModuleRegistrationStoreTests
{
    private const string OperatorKey = "hv_IntegrationOperatorKey0000000000";

    [Fact]
    public async Task DeclarePostPublisher_ShouldReturnTheSameRow_WhenConcurrentDeclarationsShareAName()
    {
        await using var host = await ModuleHost.StartAsync();
        using var firstScope = host.Services.CreateScope();
        using var secondScope = host.Services.CreateScope();
        var first = firstScope.ServiceProvider.GetRequiredService<IPostPublisherDeclarations>();
        var second = secondScope.ServiceProvider.GetRequiredService<IPostPublisherDeclarations>();
        var spec = new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = "example", Name = "Example", Description = "The first description." };

        var results = await Task.WhenAll(
            first.DeclarePostPublisherAsync(spec),
            second.DeclarePostPublisherAsync(spec with { Key = "example_uz", Name = "EXAMPLE", Description = "The second description." }));

        Value(results[0]).Should().BeEquivalentTo(Value(results[1]));
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_publishers WHERE lower(name) = 'example'")).Should().Be(1);
    }

    [Fact]
    public async Task RegisterPostSource_ShouldStoreSnakeCaseTextAndJsonb_WhenTheSchemaChecksThem()
    {
        await using var host = await ModuleHost.StartAsync();
        var broker = Broker(host);

        var source = Value(await broker.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = (PostSourceSpecs.Web("@WoWTwo") with { Type = PostSourceType.YouTube, Url = new Uri("https://www.youtube.com/@wowtwo") }) with { PostPublisherKey = await broker.Declarer().PublisherKeyAsync("@WoWTwo") },
            CheckPolicy = "none",
            CapabilityPolicy = new CapabilityPolicy { MonthUsd = 30m },
        }));

        (await host.ScalarAsync<string>($"SELECT type::text || '|' || key || '|' || url FROM scfd.post_sources WHERE id = '{source.Id}'"))
            .Should().Be("you_tube|wowtwo_source|https://www.youtube.com/@wowtwo");
        (await host.ScalarAsync<string>($"SELECT capability_policy ->> 'monthUsd' FROM scfd.post_sources WHERE id = '{source.Id}'")).Should().Be("30");
        (await host.ScalarAsync<string>($"SELECT p.key FROM scfd.post_sources s JOIN scfd.check_policies p ON p.id = s.check_policy_id WHERE s.id = '{source.Id}'"))
            .Should().Be("none");
    }

    [Fact]
    public async Task UpdatedAt_ShouldBeSet_WhenARowIsUpdatedThroughEfOrSql()
    {
        await using var host = await ModuleHost.StartAsync();
        var source = Value(await Broker(host).Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("afisha.uz", PostSourceReadMethod.Sitemap) with { PostPublisherKey = await Broker(host).Declarer().PublisherKeyAsync("afisha.uz") },
        }));
        var sourceTime = $"SELECT updated_at FROM scfd.post_sources WHERE id = '{source.Id}'";
        var sourceCreationTime = $"SELECT created_at FROM scfd.post_sources WHERE id = '{source.Id}'";
        var publisherTime = $"SELECT updated_at FROM scfd.post_publishers WHERE id = '{source.PostPublisherId}'";
        var declaredAt = host.Clock.GetUtcNow().UtcDateTime;
        (await host.ScalarAsync<DateTime>(sourceCreationTime)).Should().Be(declaredAt);
        (await host.ScalarAsync<DateTime>(sourceTime)).Should().Be(declaredAt);

        host.Clock.Advance(TimeSpan.FromHours(1));
        Value(await Broker(host).UpdatePostSourceAsync(source.Id, new PostSourceUpdate { Name = "Afisha" }));
        (await host.ScalarAsync<DateTime>(sourceTime)).Should().BeCloseTo(host.Clock.GetUtcNow().UtcDateTime, TimeSpan.FromMilliseconds(1));

        host.Clock.Advance(TimeSpan.FromHours(1));
        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ScfdDbContext>();
            (await db.PostPublishers.SingleAsync(row => row.Id == source.PostPublisherId)).Description = "Listings";
            var storedSource = await db.PostSources.SingleAsync(row => row.Id == source.Id);
            storedSource.CreatedAt = host.Clock.GetUtcNow();
            storedSource.Name = "Afisha Uzbekistan";
            await db.SaveChangesAsync();
        }
        (await host.ScalarAsync<DateTime>(sourceCreationTime)).Should().Be(declaredAt);
        (await host.ScalarAsync<DateTime>(sourceTime)).Should().BeCloseTo(host.Clock.GetUtcNow().UtcDateTime, TimeSpan.FromMilliseconds(1));
        (await host.ScalarAsync<DateTime>(publisherTime)).Should().BeCloseTo(host.Clock.GetUtcNow().UtcDateTime, TimeSpan.FromMilliseconds(1));

        host.Clock.Advance(TimeSpan.FromHours(1));
        var repository = new PostgresPostSourceCatalogRepository(
            host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), host.Clock);
        await repository.StampAsync("test.afisha", [source.Id]);
        (await host.ScalarAsync<DateTime>(sourceTime)).Should().BeCloseTo(host.Clock.GetUtcNow().UtcDateTime, TimeSpan.FromMilliseconds(1));

        host.Clock.Advance(TimeSpan.FromHours(1));
        await host.ScalarAsync<object?>($"UPDATE scfd.post_sources SET catalog_key = NULL, updated_at = NULL WHERE id = '{source.Id}'");
        await repository.RecordSetUpAsync("test.afisha", [source.Id], overrideOff: false);
        (await host.ScalarAsync<DateTime>(sourceTime)).Should().BeCloseTo(host.Clock.GetUtcNow().UtcDateTime, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task DeclarePipeline_ShouldStoreScheduleRowsAndPendingState_WhenThePostSourceIsRestricted()
    {
        await using var host = await ModuleHost.StartAsync();
        var broker = Broker(host);
        var tenant = Value(await broker.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" }));
        var source = Value(await broker.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("afisha.uz", PostSourceReadMethod.Sitemap) with { PostPublisherKey = await broker.Declarer().PublisherKeyAsync("afisha.uz") },
            Permission = PostSourcePermission.Restricted,
        }));

        var pipeline = Value(await broker.DeclarePipelineAsync(new PipelineDeclaration
        {
            
            PostSourceId = source.Id,
            Schedules = [new ScheduleDeclaration { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }],
        }));

        (await host.ScalarAsync<string>($"SELECT status || '|' || scope_key || '|' || ai_mode_type FROM scfd.pipelines WHERE id = '{pipeline.Id}'"))
            .Should().Be("pending_approval|*|off");
        (await host.ScalarAsync<string>($"SELECT type || '|' || mode_type || '|' || every_interval::text FROM scfd.schedules WHERE pipeline_id = '{pipeline.Id}'"))
            .Should().Be("post_preview_capture|interval|01:00:00");
    }

    [Fact]
    public async Task FindLiveByHash_ShouldAnswerALiveTenantKeyAndForgetItOnceRevoked_WhenTheSchemeAsks()
    {
        await using var host = await ModuleHost.StartAsync();
        var broker = Broker(host);
        var tenant = Value(await broker.RegisterTenantAsync(new TenantRegistration { Slug = "haven", Name = "Haven" }));
        var issued = Value(await broker.IssueApiKeyAsync(tenant.Id, new ApiKeyIssue { Name = "supply", Scopes = [ScfdScopeConstants.EventsRead] }));

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var record = await scope.ServiceProvider.GetRequiredService<IApiKeyRepository>()
                .FindLiveByHashAsync(ApiKeySecretFactory.ToHash(issued.Secret), CancellationToken.None);

            record.Should().Match<ApiKeyRecord>(key => key.Id == issued.Key.Id.ToString() && key.Name == "supply");
            record!.Scopes.Should().Equal(ScfdScopeConstants.EventsRead);

            await scope.ServiceProvider.GetRequiredService<IApiKeyRepository>().TouchAsync(record.Id, host.Clock.GetUtcNow(), CancellationToken.None);
        }

        Value(await broker.GetApiKeyAsync(issued.Key.Id)).LastUsedAtUtc.Should().Be(host.Clock.GetUtcNow());

        Value(await broker.RevokeApiKeyAsync(tenant.Id, issued.Key.Id));

        await using var after = host.Services.CreateAsyncScope();
        (await after.ServiceProvider.GetRequiredService<IApiKeyRepository>()
            .FindLiveByHashAsync(ApiKeySecretFactory.ToHash(issued.Secret), CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task FindLiveByHash_ShouldForgetAKey_WhenItExpired()
    {
        await using var host = await ModuleHost.StartAsync();
        var broker = Broker(host);
        var tenant = Value(await broker.RegisterTenantAsync(new TenantRegistration { Slug = "sift", Name = "Sift" }));
        var issued = Value(await broker.IssueApiKeyAsync(tenant.Id, new ApiKeyIssue
        {
            Name = "short",
            Scopes = [ScfdScopeConstants.PostsRead],
            ExpiresAtUtc = host.Clock.GetUtcNow().AddHours(1),
        }));

        host.Clock.Advance(TimeSpan.FromHours(2));

        await using var scope = host.Services.CreateAsyncScope();
        (await scope.ServiceProvider.GetRequiredService<IApiKeyRepository>()
            .FindLiveByHashAsync(ApiKeySecretFactory.ToHash(issued.Secret), CancellationToken.None)).Should().BeNull();
    }

    [Fact]
    public async Task FindLiveByHash_ShouldGrantEveryScopeToTheOperatorKey_WhenItIsConfigured()
    {
        await using var host = await ModuleHost.StartAsync(OperatorKey);

        await using var scope = host.Services.CreateAsyncScope();
        var record = await scope.ServiceProvider.GetRequiredService<IApiKeyRepository>()
            .FindLiveByHashAsync(ApiKeySecretFactory.ToHash(OperatorKey), CancellationToken.None);

        record!.Id.Should().Be(ApiKeyConstants.OperatorKeyId);
        record.Scopes.Should().BeEquivalentTo(ScfdScopeConstants.All);
    }

    [Fact]
    public async Task DeclarePostSource_ShouldRefuseARobotsIgnore_NamingTheSourceAndTheRule()
    {
        await using var host = await ModuleHost.StartAsync();
        var declarer = Broker(host).Declarer();

        var error = Error(await declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("olx.uz", PostSourceReadMethod.Sitemap) with { PostPublisherKey = await declarer.PublisherKeyAsync("olx.uz") },
            RobotsPolicyType = RobotsPolicyType.Ignore,
        }));

        error.Type.Should().Be(AppErrorType.Validation);
        error.Message.Should().Contain("'olx_uz_source'").And.Contain("'robots-ignore'");
        Value(await Broker(host).ListPostSourcesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task DeclarePostSource_ShouldRefuseAMalformedCapabilityPolicy_NamingTheSourceAndTheRule()
    {
        await using var host = await ModuleHost.StartAsync();
        var declarer = Broker(host).Declarer();

        var error = Error(await declarer.DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web("olx.uz", PostSourceReadMethod.Sitemap) with { PostPublisherKey = await declarer.PublisherKeyAsync("olx.uz") },
            CapabilityPolicy = new CapabilityPolicy { MonthUsd = -1 },
        }));

        error.Type.Should().Be(AppErrorType.Validation);
        error.Message.Should().Contain("'olx_uz_source'").And.Contain("'capability-policy'");
        Value(await Broker(host).ListPostSourcesAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task DeclarePostSource_ShouldRefuseAPublisherKeyNoCodeDeclared_NamingThePostSourceTheRuleAndTheKey()
    {
        await using var host = await ModuleHost.StartAsync();
        var declarer = Broker(host).Declarer();
        var declaration = new PostSourceRegistration { Spec = PostSourceSpecs.Web("olx.uz", PostSourceReadMethod.Sitemap) };

        var unknown = Error(await declarer.DeclarePostSourceAsync(declaration));
        await declarer.PublisherIdAsync("other.uz");
        var wrong = Error(await declarer.DeclarePostSourceAsync(declaration));
        var blank = Error(await declarer.DeclarePostSourceAsync(declaration with { Spec = declaration.Spec with { PostPublisherKey = string.Empty } }));

        blank.Type.Should().Be(AppErrorType.Validation);
        new[] { unknown, wrong }.Should().OnlyContain(error => error.Type == AppErrorType.NotFound && error.Message.Contains("'olx_uz_source'")
            && error.Message.Contains("'publisher-naming'") && error.Message.Contains("'olx_uz'") && error.Message.Contains("post source"));
        Value(await Broker(host).ListPostSourcesAsync()).Should().BeEmpty();

        var filed = Value(await declarer.DeclarePostSourceAsync(declaration with { Spec = declaration.Spec with { PostPublisherKey = await declarer.PublisherKeyAsync("olx.uz") } }));
        filed.PostPublisherId.Should().Be(await declarer.PublisherIdAsync("olx.uz"));
    }

    private static IRegistrationBroker Broker(ModuleHost host) =>
        host.Services.CreateScope().ServiceProvider.GetRequiredService<IRegistrationBroker>();

    private static AppError Error<T>(Result<T> result) where T : notnull =>
        result is Result<T>.Failure failure ? failure.Error : throw new Xunit.Sdk.XunitException("Expected a failure.");

    private static T Value<T>(Result<T> result) where T : notnull =>
        result is Result<T>.Success success
            ? success.Value
            : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
}
