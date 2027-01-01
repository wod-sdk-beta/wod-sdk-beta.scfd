using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Mediator.Result;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;
using WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;

namespace Scfd.Tests.Unit.Tenants;

/// <summary>The pipeline routes a tenant reaches: the scope ports.</summary>
public sealed class TenantRouteGuardTests
{
    [Fact]
    public async Task DeclarePipeline_ShouldRefuseATenantAScopeOnAnotherPort()
    {
        var world = await WorldAsync();
        var handler = Pipelines(world);
        var source = (await world.Registry.DeclareContentSourceAsync(await ContentSource(world, "ports.example"), CancellationToken.None)).ValueOrThrow();

        PipelineDeclaration At(string url)
        {
            return new() { ContentSourceId = source.Id, Scope = new() { Url = url } };
        }

        Error(await handler.HandleAsync(new DeclarePipelineCommand(At("https://ports.example:8443/events"), world.Tenant), CancellationToken.None))
            .Should().Be(AppErrorType.Forbidden);
        Error(await handler.HandleAsync(new DeclarePipelineCommand(At("http://ports.example:443/events"), world.Tenant), CancellationToken.None))
            .Should().Be(AppErrorType.Forbidden);
        Data(await handler.HandleAsync(new DeclarePipelineCommand(At("https://ports.example/events"), world.Tenant), CancellationToken.None))
            .Scope.Url.Should().Be("https://ports.example/events");
        Data(await handler.HandleAsync(new DeclarePipelineCommand(At("https://ports.example:443/archive"), world.Tenant), CancellationToken.None))
            .Scope.Url.Should().Be("https://ports.example:443/archive");
        Data(await handler.HandleAsync(new DeclarePipelineCommand(At("https://ports.example:8443/operator"), world.Operator), CancellationToken.None))
            .Scope.Url.Should().Be("https://ports.example:8443/operator");
    }

    [Fact]
    public async Task UpdatePipeline_ShouldKeepAStoredPort_AndRefuseANewOne()
    {
        var world = await WorldAsync();
        var handler = Pipelines(world);
        var source = (await world.Registry.DeclareContentSourceAsync(await ContentSource(world, "kept.example"), CancellationToken.None)).ValueOrThrow();
        var operators = Data(await handler.HandleAsync(new DeclarePipelineCommand(
            new() { ContentSourceId = source.Id, Scope = new() { Url = "https://kept.example:8443/archive" } },
            world.Operator), CancellationToken.None));

        PipelineUpdate To(string url)
        {
            return new() { Scope = new() { Url = url }, Schedules = [] };
        }

        Data(await handler.HandleAsync(new UpdatePipelineCommand(operators.Id, To("https://kept.example:8443/archive/2026"), world.Tenant),
            CancellationToken.None)).Scope.Url.Should().Be("https://kept.example:8443/archive/2026");
        Error(await handler.HandleAsync(new UpdatePipelineCommand(operators.Id, To("https://kept.example:9443/archive"), world.Tenant),
            CancellationToken.None)).Should().Be(AppErrorType.Forbidden);

        var tenants = Data(await handler.HandleAsync(new DeclarePipelineCommand(
            new() { ContentSourceId = source.Id, Scope = new() { Url = "https://kept.example/events" } },
            world.Tenant), CancellationToken.None));

        Error(await handler.HandleAsync(new UpdatePipelineCommand(tenants.Id, To("https://kept.example:8443/events"), world.Tenant),
            CancellationToken.None)).Should().Be(AppErrorType.Forbidden);
        Data(await handler.HandleAsync(new UpdatePipelineCommand(tenants.Id, To("https://kept.example:8443/events"), world.Operator),
            CancellationToken.None)).Scope.Url.Should().Be("https://kept.example:8443/events");
    }

    private static ContentSourcesRequestHandler ContentSources(World world)
    {
        return new(world.Registry, new ContentSourceCapabilitiesResolver(new SourceReaders([])));
    }

    // The routes under test never reach the stage store or the discovery page.
    private static PipelinesRequestHandler Pipelines(World world)
    {
        return new(world.Registry, null!, null!);
    }

    private sealed record World(
        FakeRegistrationBroker Registry,
        Caller Tenant,
        Caller Operator);

    private static async Task<World> WorldAsync()
    {
        var registry = new FakeRegistrationBroker(SystemUtcClock.Instance);
        var tenant = (await registry.RegisterTenantAsync(new() { Slug = "guard", Name = "Guard" })).ValueOrThrow();

        return new(registry, new Caller(IsOperator: false, tenant.Id), new Caller(IsOperator: true, TenantId: null));
    }

    private static async Task<ContentSourceRegistration> ContentSource(World world, string handle)
    {
        return new()
        {
            Spec = ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await world.Registry.PublisherKeyAsync(handle) },
        };
    }

    private static T Data<T>(AppResult<T> result) where T : notnull
    {
        return Assert.IsType<AppResult<T>.Success>(result).Data;
    }

    private static AppErrorType Error<T>(AppResult<T> result) where T : notnull
    {
        return Assert.IsType<AppResult<T>.Failure>(result).Error.Type;
    }
}
