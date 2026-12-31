using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Answers whether post writes queue tagging: the host enabled it and composed the shared AI runner.</summary>
internal sealed class PostTagsGate(IOptions<PostTagsOptions> options, IServiceProviderIsService services)
{
    private readonly Lazy<bool> _runner = new(() => services.IsService(typeof(IAiRunner)));

    /// <summary>Gets whether tagging is on in this host.</summary>
    internal bool IsEnabled => options.Value.Enabled && _runner.Value;
}
