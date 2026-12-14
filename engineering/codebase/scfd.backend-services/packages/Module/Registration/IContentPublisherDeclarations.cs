using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Registration;

/// <summary>Defines in-process content publisher declaration.</summary>
internal interface IContentPublisherDeclarations
{
    /// <summary>Declares a content publisher.</summary>
    /// <remarks>Returns the stored publisher unchanged on a key match, then on a case-insensitive name match.</remarks>
    /// <param name="spec">The publisher to declare.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The publisher, or <c>Validation</c> if its name, key or description is missing or malformed.</returns>
    Task<Result<ContentPublisherModel>> DeclareContentPublisherAsync(ContentPublisherSpec spec, CancellationToken cancellationToken = default);
}
