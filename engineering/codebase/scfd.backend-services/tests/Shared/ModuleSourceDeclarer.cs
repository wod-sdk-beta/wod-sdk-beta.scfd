using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Shared;

/// <summary>Holds the extension a test reaches a registry's code declarations through.</summary>
public static class PostSourceDeclarations
{
    /// <summary>Returns the declarations behind a registry: the fake declares for itself, the module through its internal ones.</summary>
    /// <param name="registry">The registry the test holds.</param>
    public static IPostSourceDeclarer Declarer(this IRegistrationBroker registry) => registry switch
    {
        IPostSourceDeclarer declarer => declarer,
        IPostSourceDeclarations declarations => new ModuleSourceDeclarer(declarations),
        _ => throw new InvalidOperationException($"{registry.GetType().Name} declares no sources: only the module and the fake do."),
    };
}

/// <summary>Hands a test the module's own source and publisher declarations, the way the test kit's suites reach them.</summary>
public sealed class ModuleSourceDeclarer : IPostSourceDeclarer
{
    private readonly IPostSourceDeclarations declarations;

    internal ModuleSourceDeclarer(IPostSourceDeclarations declarations) => this.declarations = declarations;

    /// <summary>Wraps the declarations a host's container holds.</summary>
    /// <param name="services">The container of the module under test.</param>
    public static ModuleSourceDeclarer From(IServiceProvider services) =>
        new(services.GetRequiredService<IPostSourceDeclarations>());

    /// <inheritdoc />
    public Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(PostPublisherSpec spec, CancellationToken cancellationToken = default) =>
        declarations.DeclarePostPublisherAsync(spec, cancellationToken);

    /// <inheritdoc />
    public Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration registration, CancellationToken cancellationToken = default) =>
        declarations.DeclarePostSourceAsync(registration, cancellationToken);
}

/// <summary>Hands a test the declarations of an in-process service host, one scope per call: the host's module declares for it.</summary>
public sealed class HostSourceDeclarer(IServiceProvider services) : IPostSourceDeclarer
{
    /// <summary>Declares a source the way a provisioner does, under a publisher named after its handle.</summary>
    /// <param name="spec">The source's specification.</param>
    /// <param name="handle">The name the source's publisher is known by.</param>
    public async Task<PostSourceModel> DeclareAsync(PostSourceSpec spec, string handle) =>
        (await DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = spec,
            PostPublisherId = await this.PublisherIdAsync(handle),
        })).ValueOrThrow();

    /// <summary>Declares an own-fetch site source the way a provisioner does, under a publisher named after its handle.</summary>
    /// <param name="handle">The source's host name.</param>
    public Task<PostSourceModel> DeclareSiteAsync(string handle) => DeclareAsync(PostSourceSpecs.Web(handle, PostSourceReadMethod.Sitemap), handle);

    /// <inheritdoc />
    public async Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(PostPublisherSpec spec, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<IPostSourceDeclarations>().DeclarePostPublisherAsync(spec, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration registration, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<IPostSourceDeclarations>().DeclarePostSourceAsync(registration, cancellationToken);
    }
}
