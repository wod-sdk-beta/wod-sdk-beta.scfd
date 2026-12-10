using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Declares post sources inside the host, on top of the publisher declarations; no route carries it.</summary>
internal interface IPostSourceDeclarations : IPostPublisherDeclarations
{
    /// <summary>Declares a source under a handle unique in its family, filed under its publisher.</summary>
    /// <param name="declaration">The source to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source, or an error for an invalid value, a missing publisher or a handle already held.</returns>
    Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration declaration, CancellationToken cancellationToken = default);
}
