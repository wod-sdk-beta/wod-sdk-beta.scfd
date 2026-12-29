using WoD.Sdk.Beta.Be.Scfd.Collection.Collection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;

namespace ScfdAdapters.Tests.Integration.Comparison;

/// <summary>Reads Afisha through the collection package's own base, which no production type does.</summary>
/// <param name="collector">The static page collector.</param>
/// <param name="reader">Afisha's reader.</param>
internal sealed class AfishaCollectionBroker(StaticPageCollector collector, AfishaCaptureReader reader) : StaticSourceCollectionBroker(collector)
{
    /// <inheritdoc />
    public override string SourceKey => AfishaContentPackage.SourceKey;

    /// <inheritdoc />
    protected override IReadOnlyList<ICaptureReader> Readers { get; } = [reader];

    /// <inheritdoc />
    protected override IReadOnlyCollection<string> Hosts { get; } = ["www.afisha.uz", "afisha.uz"];

    /// <inheritdoc />
    protected override TimeSpan? MinDelay => TimeSpan.FromSeconds(2);
}
