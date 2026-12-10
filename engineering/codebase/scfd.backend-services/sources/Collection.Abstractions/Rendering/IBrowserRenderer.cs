using WoW.Two.Sdk.Beta.Be.Foundation.Results;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Rendering;

/// <summary>Renders pages that show their content only through JavaScript.</summary>
/// <remarks>Use it for content, never to get past a challenge.</remarks>
public interface IBrowserRenderer
{
    /// <summary>Renders a page.</summary>
    /// <param name="request">The page to render.</param>
    /// <param name="cancellationToken">The token that cancels the call.</param>
    /// <returns>The page; <c>OperationTimeout</c> past the timeout, <c>ExternalUnavailable</c> on a crash.</returns>
    Task<Result<RenderResult>> RenderAsync(RenderRequest request, CancellationToken cancellationToken = default);
}
