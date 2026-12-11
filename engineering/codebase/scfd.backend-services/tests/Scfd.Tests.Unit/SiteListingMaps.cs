using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.ScfdAdapters.BirBir;
using WoD.Sdk.Beta.Be.ScfdAdapters.Hata;
using WoD.Sdk.Beta.Be.ScfdAdapters.Joymee;
using WoD.Sdk.Beta.Be.ScfdAdapters.Olx;
using WoD.Sdk.Beta.Be.ScfdAdapters.SalomUy;

namespace Scfd.Tests.Unit;

/// <summary>Holds the listing field maps of the readers the image ships, as the deployed host collects them.</summary>
internal static class SiteListingMaps
{
    /// <summary>Gets the maps of OLX, Joymee, BirBir, SalomUy and HATA.</summary>
    internal static ListingFieldMaps All { get; } = new([
        new OlxSourceAdapter(), new JoymeeSourceAdapter(), new BirBirSourceAdapter(), new SalomUySourceAdapter(), new HataSourceAdapter(),
    ]);
}
