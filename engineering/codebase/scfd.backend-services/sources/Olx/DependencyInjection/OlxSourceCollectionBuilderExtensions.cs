using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Olx;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.DependencyInjection;

/// <summary>Adds OLX.uz to a Sources registration.</summary>
public static class OlxSourceCollectionBuilderExtensions
{
    /// <summary>Registers OLX's reader and its challenge detector, and <see cref="OlxSourceCollectionBroker"/> under the
    /// key <c>olx-uz</c> and as <c>ISourceCollectionBroker&lt;OlxGetAllRequest&gt;</c>.</summary>
    /// <param name="builder">The Sources registration.</param>
    /// <returns>The same builder.</returns>
    /// <remarks>A second call adds nothing.</remarks>
    public static SourceCollectionBuilder AddOlxSourceCollectionBroker(this SourceCollectionBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.TryAddSingleton<OlxCaptureReader>();
        builder.Services.AddChallengeDetector<OlxCaptureReader>();

        return builder.AddSourceCollectionBroker<OlxSourceCollectionBroker>("olx-uz");
    }
}
