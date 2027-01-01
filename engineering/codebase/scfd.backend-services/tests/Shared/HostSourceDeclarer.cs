using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Shared;

/// <summary>Gives access to the declarations of an in-process service host, one scope per call.</summary>
public sealed class HostSourceDeclarer(IServiceProvider services) : IContentSourceDeclarer
{
    /// <summary>Declares a source the way a provisioner does, under a publisher named after its handle.</summary>
    /// <param name="spec">The source's specification.</param>
    /// <param name="handle">The name the source's publisher is known by.</param>
    public async Task<ContentSourceModel> DeclareAsync(ContentSourceSpec spec, string handle)
    {
        return (await DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = spec with { ContentPublisherKey = await this.PublisherKeyAsync(handle) },
        })).ValueOrThrow();
    }

    /// <summary>Declares an own-fetch site source the way a provisioner does, filed under its handle.</summary>
    /// <param name="handle">The source's host name.</param>
    public Task<ContentSourceModel> DeclareSiteAsync(string handle)
    {
        return DeclareAsync(ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap), handle);
    }

    /// <inheritdoc />
    public async Task<Result<ContentPublisherDto>> DeclareContentPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();

        return await new ModuleSourceDeclarer(scope.ServiceProvider, services).DeclareContentPublisherAsync(spec, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration registration, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();

        return await new ModuleSourceDeclarer(scope.ServiceProvider, services).DeclareContentSourceAsync(registration, cancellationToken);
    }
}
