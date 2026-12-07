using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers;
using WoW.Two.Sdk.Beta.Be.Scfd.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Defines in-process post publisher declaration.</summary>
internal interface IPostPublisherDeclarations
{
    /// <summary>Declares a post publisher.</summary>
    /// <remarks>Returns the stored publisher unchanged on a key match, then on a case-insensitive name match.</remarks>
    /// <param name="spec">The publisher to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher, or <c>Validation</c> if its name, key or description is missing or malformed.</returns>
    Task<Result<PostPublisherModel>> DeclarePostPublisherAsync(PostPublisherSpec spec, CancellationToken cancellationToken = default);
}
