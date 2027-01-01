namespace WoD.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>The base of a registry's browser-rendered broker: a render behind the host gate.</summary>
/// <remarks>Derive only for JavaScript-only pages; needs an <c>IBrowserRenderer</c> registered.</remarks>
/// <param name="collector">The rendered page collector.</param>
public abstract class BrowserRenderedSourceCollectionBroker(RenderedPageCollector collector) : SourceCollectionBroker
{
    private readonly RenderedPageCollector _collector = collector ?? throw new ArgumentNullException(nameof(collector));

    /// <inheritdoc />
    public sealed override SourceCollectionModeType ModeType => SourceCollectionModeType.BrowserRendered;

    private protected sealed override Task<CollectedPage> CollectAsync(PageCollectionRequest request, CancellationToken cancellationToken)
    {
        return _collector.CollectAsync(request, cancellationToken);
    }
}
