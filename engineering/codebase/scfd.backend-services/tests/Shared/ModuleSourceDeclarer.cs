using Microsoft.Extensions.DependencyInjection;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

// ReSharper disable once CheckNamespace
namespace Scfd.Tests.Shared;

/// <summary>Holds the extension a test reaches a registry's code declarations through.</summary>
internal static class PostSourceDeclarations
{
    /// <summary>Returns the declarations behind a registry: the fake declares for itself, the module through its internal ones.</summary>
    /// <param name="registry">The registry the test holds.</param>
    internal static IPostSourceDeclarer Declarer(this IRegistrationBroker registry) => registry switch
    {
        IPostSourceDeclarer declarer => declarer,
        IPostSourceDeclarations declarations => new ModuleSourceDeclarer(declarations),
        _ => throw new InvalidOperationException($"{registry.GetType().Name} declares no sources: only the module and the fake do."),
    };
}

/// <summary>Hands a test the module's own source and publisher declarations, the way the test kit's suites reach them.</summary>
internal sealed class ModuleSourceDeclarer(IPostSourceDeclarations declarations) : IPostSourceDeclarer
{
    /// <summary>Wraps the declarations a host's container holds.</summary>
    /// <param name="services">The container of the module under test.</param>
    internal static ModuleSourceDeclarer From(IServiceProvider services) =>
        new(services.GetRequiredService<IPostSourceDeclarations>());

    /// <inheritdoc />
    public Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(PostPublisherSpec spec, CancellationToken cancellationToken = default) =>
        declarations.DeclarePostPublisherAsync(spec, cancellationToken);

    /// <inheritdoc />
    public Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration registration, CancellationToken cancellationToken = default) =>
        declarations.DeclarePostSourceAsync(registration, cancellationToken);
}

/// <summary>Hands a test the declarations of an in-process service host, one scope per call: the host's module declares for it.</summary>
internal sealed class HostSourceDeclarer(IServiceProvider services) : IPostSourceDeclarer
{
    /// <summary>Declares a source the way a provisioner does, under a publisher named after its handle.</summary>
    /// <param name="family">The source's family.</param>
    /// <param name="handle">The source's handle.</param>
    /// <param name="posture">How the source's posts are reached.</param>
    internal async Task<PostSourceModel> DeclareAsync(PostSourceFamily family, string handle, PostSourcePosture posture) =>
        (await DeclarePostSourceAsync(new PostSourceRegistration
        {
            Family = family, PostPublisherId = await this.PublisherIdAsync(handle), Handle = handle, Posture = posture,
        })).ValueOrThrow();

    /// <summary>Declares an own-fetch site source the way a provisioner does, under a publisher named after its handle.</summary>
    /// <param name="handle">The source's host name.</param>
    internal Task<PostSourceModel> DeclareSiteAsync(string handle) => DeclareAsync(PostSourceFamily.Site, handle, PostSourcePosture.OwnFetch);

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
