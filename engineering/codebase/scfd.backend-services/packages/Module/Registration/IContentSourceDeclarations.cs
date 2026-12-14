using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Declares content sources inside the host, on top of the publisher declarations; no route carries it.</summary>
internal interface IContentSourceDeclarations : IContentPublisherDeclarations
{
    /// <summary>Declares a source under a handle unique in its family, filed under its publisher.</summary>
    /// <param name="declaration">The source to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source, or an error for an invalid value, a missing publisher or a handle already held.</returns>
    Task<Result<ContentSourceModel>> DeclareContentSourceAsync(ContentSourceRegistration declaration, CancellationToken cancellationToken = default);
}
