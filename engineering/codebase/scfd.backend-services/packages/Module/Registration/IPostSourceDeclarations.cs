using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Declares post sources inside the host, on top of the publisher declarations; no broker contract or route
/// carries it. Every source names a publisher declared in code: the declaration refuses one that names none.</summary>
internal interface IPostSourceDeclarations : IPostPublisherDeclarations
{
    /// <summary>Declares a source under a handle no other source of its family holds, filed under the publisher it names.</summary>
    /// <param name="declaration">The source to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source; <c>Validation</c> for a missing publisher, a malformed handle, an authority outside 0–100, an
    /// unknown retention class or check policy, or a malformed capability policy, <c>NotFound</c> for a publisher no code
    /// declared, <c>Conflict</c> for a taken handle.</returns>
    Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration declaration, CancellationToken cancellationToken = default);
}
