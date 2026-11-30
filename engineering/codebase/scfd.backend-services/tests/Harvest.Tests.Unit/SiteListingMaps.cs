using WoW.Two.Sdk.Beta.Be.Harvest.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.BirBir;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Hata;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Joymee;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.Olx;
using WoW.Two.Sdk.Beta.Be.HarvestAdapters.SalomUy;

namespace Harvest.Tests.Unit;

/// <summary>Holds the listing field maps of the readers the image ships, as the deployed host collects them.</summary>
internal static class SiteListingMaps
{
    /// <summary>Gets the maps of OLX, Joymee, BirBir, SalomUy and HATA.</summary>
    internal static ListingFieldMaps All { get; } = new([
        new OlxSourceAdapter(), new JoymeeSourceAdapter(), new BirBirSourceAdapter(), new SalomUySourceAdapter(), new HataSourceAdapter(),
    ]);
}
