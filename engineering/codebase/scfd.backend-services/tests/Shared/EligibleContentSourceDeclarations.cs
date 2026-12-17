using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Shared;

/// <summary>Declares through the module and makes each declared source eligible on its host.</summary>
/// <param name="inner">The module's declarations.</param>
/// <param name="host">The services of the host the declarations belong to.</param>
internal sealed class EligibleContentSourceDeclarations(IContentSourceDeclarations inner, IServiceProvider host) : IContentSourceDeclarations
{
    /// <inheritdoc />
    public Task<Result<ContentPublisherDto>> DeclareContentPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default) =>
        inner.DeclareContentPublisherAsync(spec, cancellationToken);

    /// <inheritdoc />
    public async Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration declaration, CancellationToken cancellationToken = default)
    {
        var declared = await inner.DeclareContentSourceAsync(declaration, cancellationToken);

        if (declared is Result<ContentSourceModel>.Success { Value: var source })
            host.MakeContentSourceEligible(source.Id);

        return declared;
    }
}
