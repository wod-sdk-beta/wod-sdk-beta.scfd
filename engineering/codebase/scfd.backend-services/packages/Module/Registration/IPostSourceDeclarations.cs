using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Declares post sources inside the host, on top of the publisher declarations; no broker contract or route
/// carries it. Every source names a publisher declared in code, and every declaration passes the gates the removed
/// registration handler enforced (<c>publisher-naming</c>, <c>robots-ignore</c>, <c>capability-policy</c>): a refusal
/// names the source and the rule, and a provisioner's setup fails with it.</summary>
internal interface IPostSourceDeclarations : IPostPublisherDeclarations
{
    /// <summary>Declares a source under a handle no other source of its family holds, filed under the publisher it names.</summary>
    /// <param name="declaration">The source to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The source, or an error for invalid registration values, a missing publisher or a handle already held
    /// by another source in the same family.</returns>
    Task<Result<PostSourceModel>> DeclarePostSourceAsync(PostSourceRegistration declaration, CancellationToken cancellationToken = default);
}
