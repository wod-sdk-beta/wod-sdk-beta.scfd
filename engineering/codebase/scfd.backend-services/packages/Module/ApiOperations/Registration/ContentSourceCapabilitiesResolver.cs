using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Module.ApiOperations.Registration;

/// <summary>Describes what the reader bound to a source can do, without making a source request.</summary>
/// <param name="readers">Which reader serves each source.</param>
public sealed class ContentSourceCapabilitiesResolver(SourceReaders readers)
{
    /// <summary>Returns safe local capabilities for an already-authorized source.</summary>
    public ContentSourceCapabilitiesModel Describe(ContentSourceModel source)
    {
        ISourceAdapter? adapter = readers.Of(source);
        ContentSourceConfigurationModel configuration = adapter is IContentSourceConfigurationProvider provider
            ? provider.DescribeConfiguration(source)
            : new()
            {
                DisplayName = adapter?.Key ?? "No installed adapter",
                ReadinessType = adapter is null ? ContentSourceReadinessType.Unavailable : ContentSourceReadinessType.Ready,
                Message = adapter is null ? "This runtime has no adapter for this content source family." : "Remote access is checked during execution.",
                ScopeSchema = ContentSourceScopeSchemas.WebUrl("Use a URL on the registered content source host, including its filters.", false),
            };
        return new()
        {
            ContentSourceId = source.Id,
            AdapterKey = adapter?.Key,
            WorkTypes = adapter?.Describe(source).Plans.Where(plan => plan.Value.Count > 0).Select(plan => plan.Key).Order().ToArray() ?? [],
            Configuration = configuration,
        };
    }
}
