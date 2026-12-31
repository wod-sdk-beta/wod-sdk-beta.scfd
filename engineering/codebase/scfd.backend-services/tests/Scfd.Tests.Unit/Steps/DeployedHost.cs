using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.Steps;

/// <summary>Builds the deployed host's service registrations once, with nothing started.</summary>
public sealed class DeployedHost : IDisposable
{
    private readonly ServiceProvider _root;
    private readonly IServiceScope _scope;

    /// <summary>Builds the registrations <c>Scfd.Api</c> composes at startup and resolves its step seams.</summary>
    public DeployedHost()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        // The module's options need a connection string to resolve; resolving a broker opens no connection.
        builder.Configuration["DatabaseSettings:ConnectionString"] = "Host=localhost;Database=scfd_conformance;Username=conformance;Password=unused";
        builder.Configure();
        builder.Services.AddFakeFiles();
        Registrations = [.. builder.Services];
        _root = builder.Services.BuildServiceProvider();
        _scope = _root.CreateScope();
        Adapters = [.. _scope.ServiceProvider.GetServices<ISourceAdapter>()];
        Brokers = [.. _scope.ServiceProvider.GetServices<IStepBroker>()];
        Processors = [.. _scope.ServiceProvider.GetKeyedServices<ICaptureProcessor>(KeyedService.AnyKey)];
    }

    /// <summary>Gets every service registration the host composes.</summary>
    public IReadOnlyList<ServiceDescriptor> Registrations { get; }

    /// <summary>Gets the registered source adapters, in registration order.</summary>
    public IReadOnlyList<ISourceAdapter> Adapters { get; }

    /// <summary>Gets the registered step brokers.</summary>
    public IReadOnlyList<IStepBroker> Brokers { get; }

    /// <summary>Gets the registered capture processors, resolved by any key.</summary>
    public IReadOnlyList<ICaptureProcessor> Processors { get; }

    /// <summary>Gets the services the host resolves from.</summary>
    public IServiceProvider Services => _scope.ServiceProvider;

    /// <inheritdoc />
    public void Dispose()
    {
        // The host registers services that dispose only asynchronously, which the synchronous disposal refuses.
        ((IAsyncDisposable)_scope).DisposeAsync().AsTask().GetAwaiter().GetResult();
        _root.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}
