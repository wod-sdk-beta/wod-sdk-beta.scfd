using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Shared;

/// <summary>Holds the extension that reaches a registry's code declarations.</summary>
public static class ContentSourceDeclarations
{
    /// <summary>Returns the declarations behind a registry, whether it is the fake or the module.</summary>
    /// <param name="registry">The registry the test holds.</param>
    public static IContentSourceDeclarer Declarer(this IRegistrationBroker registry) => DeclarerOn(registry, null);

    /// <summary>Returns the declarations behind a registry and makes each source it declares eligible on its host.</summary>
    /// <param name="registry">The registry the test holds.</param>
    /// <param name="host">The services of the host that runs the engine over the registry's store.</param>
    public static IContentSourceDeclarer Declarer(this IRegistrationBroker registry, IServiceProvider host) => DeclarerOn(registry, host);

    private static IContentSourceDeclarer DeclarerOn(IRegistrationBroker registry, IServiceProvider? host) => registry switch
    {
        IContentSourceDeclarer declarer => declarer,
        IContentSourceDeclarations declarations => new ModuleSourceDeclarer(declarations, host),
        _ => throw new InvalidOperationException($"{registry.GetType().Name} declares no sources: only the module and the fake do."),
    };
}

/// <summary>Gives access to the module's own source and publisher declarations.</summary>
public sealed class ModuleSourceDeclarer : IContentSourceDeclarer
{
    private readonly IContentSourceDeclarations declarations;
    private readonly IServiceProvider? host;

    internal ModuleSourceDeclarer(IContentSourceDeclarations declarations, IServiceProvider? host)
    {
        this.declarations = declarations;
        this.host = host;
    }

    /// <summary>Wraps the declarations a host's container holds and makes each declared source eligible.</summary>
    /// <param name="services">The container of the module under test.</param>
    public static ModuleSourceDeclarer From(IServiceProvider services) =>
        new(services.GetRequiredService<IContentSourceDeclarations>(), services);

    /// <inheritdoc />
    public Task<Result<ContentPublisherDto>> DeclareContentPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default) =>
        declarations.DeclareContentPublisherAsync(spec, cancellationToken);

    /// <inheritdoc />
    public async Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration registration, CancellationToken cancellationToken = default)
    {
        var declared = await declarations.DeclareContentSourceAsync(registration, cancellationToken);

        if (host is not null && declared is Result<ContentSourceModel>.Success { Value: var source })
            host.MakeContentSourceEligible(source.Id);

        return declared;
    }
}

/// <summary>Gives access to the declarations of an in-process service host, one scope per call.</summary>
public sealed class HostSourceDeclarer(IServiceProvider services) : IContentSourceDeclarer
{
    /// <summary>Declares a source the way a provisioner does, under a publisher named after its handle.</summary>
    /// <param name="spec">The source's specification.</param>
    /// <param name="handle">The name the source's publisher is known by.</param>
    public async Task<ContentSourceModel> DeclareAsync(ContentSourceSpec spec, string handle) =>
        (await DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = spec with { ContentPublisherKey = await this.PublisherKeyAsync(handle) },
        })).ValueOrThrow();

    /// <summary>Declares an own-fetch site source the way a provisioner does, filed under its handle.</summary>
    /// <param name="handle">The source's host name.</param>
    public Task<ContentSourceModel> DeclareSiteAsync(string handle) => DeclareAsync(ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap), handle);

    /// <inheritdoc />
    public async Task<Result<ContentPublisherDto>> DeclareContentPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<IContentSourceDeclarations>().DeclareContentPublisherAsync(spec, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration registration, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var declared = await scope.ServiceProvider.GetRequiredService<IContentSourceDeclarations>().DeclareContentSourceAsync(registration, cancellationToken);

        if (declared is Result<ContentSourceModel>.Success { Value: var source })
            services.MakeContentSourceEligible(source.Id);

        return declared;
    }
}
