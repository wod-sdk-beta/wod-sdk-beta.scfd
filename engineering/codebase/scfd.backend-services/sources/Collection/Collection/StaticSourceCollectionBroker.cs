namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>The base of a registry's static broker: a direct, paced fetch read by the registry's reader, never a browser.</summary>
/// <remarks>A registry derives <c>{Registry}StaticSourceCollectionBroker</c> from it, names its key, hosts and readers, and
/// overrides the routes, id and category hooks it needs.</remarks>
/// <param name="collector">The static page collector.</param>
public abstract class StaticSourceCollectionBroker(StaticPageCollector collector) : SourceCollectionBroker
{
    private readonly StaticPageCollector collector = collector ?? throw new ArgumentNullException(nameof(collector));

    /// <inheritdoc />
    public sealed override SourceCollectionModeType ModeType => SourceCollectionModeType.Static;

    private protected sealed override Task<CollectedPage> CollectAsync(PageCollectionRequest request, CancellationToken cancellationToken) =>
        collector.CollectAsync(request, cancellationToken);
}
