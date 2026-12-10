using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Errors;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Mediator.Result;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Commands;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Handlers;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration.Queries;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace Scfd.Tests.Unit.Tenants;

/// <summary>The pipeline routes a tenant reaches: the scope ports.</summary>
public sealed class TenantRouteGuardTests
{
    [Fact]
    public async Task DeclarePipeline_ShouldRefuseATenantAScopeOnAnotherPort()
    {
        var world = await WorldAsync();
        var handler = Pipelines(world);
        var source = Value(await world.Registry.DeclarePostSourceAsync(await PostSource(world, "ports.example"), CancellationToken.None));

        PipelineDeclaration At(string url) => new() { PostSourceId = source.Id, Scope = new() { Url = url } };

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
        var source = Value(await world.Registry.DeclarePostSourceAsync(await PostSource(world, "kept.example"), CancellationToken.None));
        var operators = Data(await handler.HandleAsync(new DeclarePipelineCommand(
            new() { PostSourceId = source.Id, Scope = new() { Url = "https://kept.example:8443/archive" } },
            world.Operator), CancellationToken.None));

        PipelineUpdate To(string url) => new() { Scope = new() { Url = url }, Schedules = [] };

        Data(await handler.HandleAsync(new UpdatePipelineCommand(operators.Id, To("https://kept.example:8443/archive/2026"), world.Tenant),
            CancellationToken.None)).Scope.Url.Should().Be("https://kept.example:8443/archive/2026");
        Error(await handler.HandleAsync(new UpdatePipelineCommand(operators.Id, To("https://kept.example:9443/archive"), world.Tenant),
            CancellationToken.None)).Should().Be(AppErrorType.Forbidden);

        var tenants = Data(await handler.HandleAsync(new DeclarePipelineCommand(
            new() { PostSourceId = source.Id, Scope = new() { Url = "https://kept.example/events" } },
            world.Tenant), CancellationToken.None));

        Error(await handler.HandleAsync(new UpdatePipelineCommand(tenants.Id, To("https://kept.example:8443/events"), world.Tenant),
            CancellationToken.None)).Should().Be(AppErrorType.Forbidden);
        Data(await handler.HandleAsync(new UpdatePipelineCommand(tenants.Id, To("https://kept.example:8443/events"), world.Operator),
            CancellationToken.None)).Scope.Url.Should().Be("https://kept.example:8443/events");
    }

    private static PostSourcesRequestHandler PostSources(World world) => new(world.Registry, new PostSourceCapabilitiesResolver([]));

    // The routes under test never reach the stage store.
    private static PipelinesRequestHandler Pipelines(World world) => new(world.Registry, null!);

    private sealed record World(FakeRegistrationBroker Registry, Caller Tenant, Caller Operator);

    private static async Task<World> WorldAsync()
    {
        var registry = new FakeRegistrationBroker();
        var tenant = Value(await registry.RegisterTenantAsync(new() { Slug = "guard", Name = "Guard" }));

        return new(registry, new Caller(IsOperator: false, tenant.Id), new Caller(IsOperator: true, TenantId: null));
    }

    private static async Task<PostSourceRegistration> PostSource(World world, string handle) => new()
    {
        Spec = PostSourceSpecs.Web(handle, PostSourceReadMethod.Sitemap) with { PostPublisherKey = await world.Registry.PublisherKeyAsync(handle) },
    };

    private static T Value<T>(Result<T> result) where T : notnull => Assert.IsType<Result<T>.Success>(result).Value;
    private static T Data<T>(AppResult<T> result) where T : notnull => Assert.IsType<AppResult<T>.Success>(result).Data;
    private static AppErrorType Error<T>(AppResult<T> result) where T : notnull => Assert.IsType<AppResult<T>.Failure>(result).Error.Type;
}
