using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;

/// <summary>Continues a Sources registration: registry libraries and the host's own settings chain from it.</summary>
/// <param name="services">The host's service collection.</param>
/// <param name="fetch">The fetch options builder.</param>
public sealed class SourceCollectionBuilder(IServiceCollection services, OptionsBuilder<SourceFetchOptions> fetch)
{
    /// <summary>Gets the host's service collection.</summary>
    public IServiceCollection Services { get; } = services;

    /// <summary>Gets the fetch options builder, for more configuration or validation.</summary>
    public OptionsBuilder<SourceFetchOptions> Fetch { get; } = fetch;
}
