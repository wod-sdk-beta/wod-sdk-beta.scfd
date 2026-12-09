using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration;

/// <summary>Resolves the same adapter precedence as run planning without making a source request.</summary>
/// <param name="adapters">The runtime's explicitly installed adapters, in registration order.</param>
public sealed class PostSourceCapabilitiesResolver(IEnumerable<ISourceAdapter> adapters)
{
    /// <summary>Returns safe local capabilities for an already-authorized source.</summary>
    public PostSourceCapabilitiesModel Describe(PostSourceModel source)
    {
        ISourceAdapter? adapter = adapters.LastOrDefault(candidate => candidate.CanServe(source));
        PostSourceConfigurationModel configuration = adapter is IPostSourceConfigurationProvider provider
            ? provider.DescribeConfiguration(source)
            : new()
            {
                DisplayName = adapter?.Key ?? "No installed adapter",
                ReadinessType = adapter is null ? PostSourceReadinessType.Unavailable : PostSourceReadinessType.Ready,
                Message = adapter is null ? "This runtime has no adapter for this post source family." : "Remote access is checked during execution.",
                ScopeSchema = PostSourceScopeSchemas.WebUrl("Use a URL on the registered post source host, including its filters.", false),
            };
        return new()
        {
            PostSourceId = source.Id,
            AdapterKey = adapter?.Key,
            WorkTypes = adapter?.Describe(source).Plans.Where(plan => plan.Value.Count > 0).Select(plan => plan.Key).Order().ToArray() ?? [],
            Configuration = configuration,
        };
    }
}
