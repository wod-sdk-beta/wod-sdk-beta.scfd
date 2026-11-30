using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;
using WoW.Two.Sdk.Beta.Be.Scfd.Containers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.Sources.Fetching;

namespace Scfd.Tests.Unit.Tenants;

/// <summary>The registration routes a tenant reaches: the source floor, the pool's non-shareable sources and scope ports.</summary>
public sealed class TenantRouteGuardTests
{
    [Fact]
    public async Task RegisterSource_ShouldRefuseATenantRobotsIgnoreOrACapabilityPolicy_AndLeaveTheOperatorFree()
    {
        var world = await WorldAsync();
        var handler = Sources(world);

        Error(await handler.HandleAsync(new RegisterSourceCommand(
            Source(world.Own, "robots.example") with { RobotsPolicy = RobotsPolicy.Ignore }, world.Tenant), CancellationToken.None))
            .Should().Be(AppErrorType.Forbidden);
        Error(await handler.HandleAsync(new RegisterSourceCommand(
            Source(world.Own, "policy.example") with { CapabilityPolicy = new() { MonthUsd = 5m } }, world.Tenant), CancellationToken.None))
            .Should().Be(AppErrorType.Forbidden);
        Data(await handler.HandleAsync(new RegisterSourceCommand(Source(world.Own, "plain.example"), world.Tenant), CancellationToken.None))
            .RobotsPolicy.Should().Be(RobotsPolicy.Obey);
        Data(await handler.HandleAsync(new RegisterSourceCommand(
            Source(world.Own, "operator.example") with { RobotsPolicy = RobotsPolicy.Ignore }, world.Operator), CancellationToken.None))
            .RobotsPolicy.Should().Be(RobotsPolicy.Ignore);

        // A refused registration writes nothing.
        Value(await world.Registry.ListSourcesAsync(world.Own.Id, CancellationToken.None)).Should().HaveCount(2);
    }

    [Fact]
    public async Task SourceReads_ShouldAnswerMissing_ForANonShareablePoolSource()
    {
        var world = await WorldAsync();
        var handler = Sources(world);
        var hidden = Value(await world.Registry.RegisterSourceAsync(Source(world.Pool, "hidden.example", false), CancellationToken.None));
        var shared = Value(await world.Registry.RegisterSourceAsync(Source(world.Pool, "shared.example"), CancellationToken.None));
        var mine = Value(await world.Registry.RegisterSourceAsync(Source(world.Own, "mine.example", false), CancellationToken.None));

        Error(await handler.HandleAsync(new GetSourceQuery(hidden.Id, world.Tenant), CancellationToken.None))
            .Should().Be(AppErrorType.NotFound);
        Error(await handler.HandleAsync(new GetSourceCapabilitiesQuery(hidden.Id, world.Tenant), CancellationToken.None))
            .Should().Be(AppErrorType.NotFound);
        Data(await handler.HandleAsync(new ListSourcesQuery(world.Pool.Id, world.Tenant), CancellationToken.None))
            .Select(source => source.Id).Should().Contain(shared.Id).And.NotContain(hidden.Id);
        Data(await handler.HandleAsync(new GetSourceQuery(shared.Id, world.Tenant), CancellationToken.None)).Id.Should().Be(shared.Id);
        // The flag does nothing in the tenant's own private container.
        Data(await handler.HandleAsync(new GetSourceQuery(mine.Id, world.Tenant), CancellationToken.None)).Id.Should().Be(mine.Id);

        Data(await handler.HandleAsync(new GetSourceQuery(hidden.Id, world.Operator), CancellationToken.None)).Id.Should().Be(hidden.Id);
        Data(await handler.HandleAsync(new ListSourcesQuery(world.Pool.Id, world.Operator), CancellationToken.None))
            .Select(source => source.Id).Should().Contain([shared.Id, hidden.Id]);
    }

    [Fact]
    public async Task PipelineReads_ShouldHideAPoolPipelineOverANonShareableSource()
    {
        var world = await WorldAsync();
        var handler = Pipelines(world);
        var hidden = Value(await world.Registry.RegisterSourceAsync(Source(world.Pool, "hidden.example", false), CancellationToken.None));
        var shared = Value(await world.Registry.RegisterSourceAsync(Source(world.Pool, "shared.example"), CancellationToken.None));
        var hiddenPipeline = Value(await world.Registry.DeclarePipelineAsync(
            new() { ContainerId = world.Pool.Id, SourceId = hidden.Id }, CancellationToken.None));
        var sharedPipeline = Value(await world.Registry.DeclarePipelineAsync(
            new() { ContainerId = world.Pool.Id, SourceId = shared.Id }, CancellationToken.None));

        Error(await handler.HandleAsync(new GetPipelineQuery(hiddenPipeline.Id, world.Tenant), CancellationToken.None))
            .Should().Be(AppErrorType.NotFound);
        Data(await handler.HandleAsync(new ListPipelinesQuery(world.Pool.Id, world.Tenant), CancellationToken.None))
            .Select(pipeline => pipeline.Id).Should().Contain(sharedPipeline.Id).And.NotContain(hiddenPipeline.Id);
        Error(await handler.HandleAsync(new UpdatePipelineCommand(hiddenPipeline.Id,
            new PipelineUpdate { Scope = hiddenPipeline.Scope, Schedules = [] }, world.Tenant), CancellationToken.None))
            .Should().Be(AppErrorType.NotFound);
        // The pool stays the operator's.
        Error(await handler.HandleAsync(new UpdatePipelineCommand(sharedPipeline.Id,
            new PipelineUpdate { Scope = sharedPipeline.Scope, Schedules = [] }, world.Tenant), CancellationToken.None))
            .Should().Be(AppErrorType.Forbidden);

        Data(await handler.HandleAsync(new GetPipelineQuery(hiddenPipeline.Id, world.Operator), CancellationToken.None))
            .Id.Should().Be(hiddenPipeline.Id);
        Data(await handler.HandleAsync(new ListPipelinesQuery(world.Pool.Id, world.Operator), CancellationToken.None))
            .Select(pipeline => pipeline.Id).Should().Contain([sharedPipeline.Id, hiddenPipeline.Id]);
    }

    [Fact]
    public async Task DeclarePipeline_ShouldRefuseATenantAScopeOnAnotherPort()
    {
        var world = await WorldAsync();
        var handler = Pipelines(world);
        var source = Value(await world.Registry.RegisterSourceAsync(Source(world.Own, "ports.example"), CancellationToken.None));

        PipelineDeclaration At(string url) => new() { ContainerId = world.Own.Id, SourceId = source.Id, Scope = new() { Url = url } };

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
        var source = Value(await world.Registry.RegisterSourceAsync(Source(world.Own, "kept.example"), CancellationToken.None));
        var operators = Data(await handler.HandleAsync(new DeclarePipelineCommand(
            new() { ContainerId = world.Own.Id, SourceId = source.Id, Scope = new() { Url = "https://kept.example:8443/archive" } },
            world.Operator), CancellationToken.None));

        PipelineUpdate To(string url) => new() { Scope = new() { Url = url }, Schedules = [] };

        Data(await handler.HandleAsync(new UpdatePipelineCommand(operators.Id, To("https://kept.example:8443/archive/2026"), world.Tenant),
            CancellationToken.None)).Scope.Url.Should().Be("https://kept.example:8443/archive/2026");
        Error(await handler.HandleAsync(new UpdatePipelineCommand(operators.Id, To("https://kept.example:9443/archive"), world.Tenant),
            CancellationToken.None)).Should().Be(AppErrorType.Forbidden);

        var tenants = Data(await handler.HandleAsync(new DeclarePipelineCommand(
            new() { ContainerId = world.Own.Id, SourceId = source.Id, Scope = new() { Url = "https://kept.example/events" } },
            world.Tenant), CancellationToken.None));

        Error(await handler.HandleAsync(new UpdatePipelineCommand(tenants.Id, To("https://kept.example:8443/events"), world.Tenant),
            CancellationToken.None)).Should().Be(AppErrorType.Forbidden);
        Data(await handler.HandleAsync(new UpdatePipelineCommand(tenants.Id, To("https://kept.example:8443/events"), world.Operator),
            CancellationToken.None)).Scope.Url.Should().Be("https://kept.example:8443/events");
    }

    private static SourcesRequestHandler Sources(World world) => new(world.Registry, new SourceCapabilitiesResolver([]));

    // The routes under test never reach the stage store.
    private static PipelinesRequestHandler Pipelines(World world) => new(world.Registry, null!);

    private sealed record World(FakeRegistrationBroker Registry, Caller Tenant, Caller Operator, ContainerModel Own, ContainerModel Pool);

    private static async Task<World> WorldAsync()
    {
        var registry = new FakeRegistrationBroker();
        var tenant = Value(await registry.RegisterTenantAsync(new() { Slug = "guard", Name = "Guard" }));
        var own = Value(await registry.RegisterContainerAsync(new() { Kind = ContainerKind.Private, TenantId = tenant.Id }));
        var pool = Value(await registry.RegisterContainerAsync(new() { Kind = ContainerKind.Pool }));

        return new(registry, new Caller(IsOperator: false, tenant.Id), new Caller(IsOperator: true, TenantId: null), own, pool);
    }

    private static SourceRegistration Source(ContainerModel container, string handle, bool shareable = true) => new()
    {
        ContainerId = container.Id, Family = SourceFamily.Site, Handle = handle, Coverage = SourceCoverage.Whole,
        Completeness = SourceCompleteness.Complete, Posture = SourcePosture.OwnFetch, PoolShareable = shareable,
    };

    private static T Value<T>(Result<T> result) where T : notnull => Assert.IsType<Result<T>.Success>(result).Value;
    private static T Data<T>(AppResult<T> result) where T : notnull => Assert.IsType<AppResult<T>.Success>(result).Data;
    private static AppErrorType Error<T>(AppResult<T> result) where T : notnull => Assert.IsType<AppResult<T>.Failure>(result).Error.Type;
}
