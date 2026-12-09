namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>The base of a registry's browser-rendered broker: a render behind the host gate, read by the same reader.</summary>
/// <remarks>A registry derives <c>{Registry}BrowserRenderedSourceCollectionBroker</c> from it only when its pages show their
/// content through JavaScript alone. Registering one without an <c>IBrowserRenderer</c> fails container validation.</remarks>
/// <param name="collector">The rendered page collector.</param>
public abstract class BrowserRenderedSourceCollectionBroker(RenderedPageCollector collector) : SourceCollectionBroker
{
    private readonly RenderedPageCollector collector = collector ?? throw new ArgumentNullException(nameof(collector));

    /// <inheritdoc />
    public sealed override SourceCollectionModeType ModeType => SourceCollectionModeType.BrowserRendered;

    private protected sealed override Task<CollectedPage> CollectAsync(PageCollectionRequest request, CancellationToken cancellationToken) =>
        collector.CollectAsync(request, cancellationToken);
}
