namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>The base of a registry's static broker: a direct, paced fetch read by the registry's reader.</summary>
/// <remarks>Name the key, hosts and readers; override the routes, id and category hooks as needed.</remarks>
/// <param name="collector">The static page collector.</param>
public abstract class StaticSourceCollectionBroker(StaticPageCollector collector) : SourceCollectionBroker
{
    private readonly StaticPageCollector _collector = collector ?? throw new ArgumentNullException(nameof(collector));

    /// <inheritdoc />
    public sealed override SourceCollectionModeType ModeType => SourceCollectionModeType.Static;

    private protected sealed override Task<CollectedPage> CollectAsync(PageCollectionRequest request, CancellationToken cancellationToken)
    {
        return _collector.CollectAsync(request, cancellationToken);
    }
}
