using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.BirBir;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.SalomUy;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

/// <summary>Represents a product's marketplace intake profile.</summary>
public sealed record MarketplaceProfile
{
    /// <summary>Gets the profile's stable key, as the verb and route name it.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the slug of the tenant that owns the subscriptions.</summary>
    public required string TenantSlug { get; init; }

    /// <summary>Gets the tenant's display name, used only when setup creates the tenant.</summary>
    public required string TenantName { get; init; }

    /// <summary>Gets the name of the consumer's tenant API key, such as the program that holds it.</summary>
    public required string Consumer { get; init; }

    /// <summary>Gets the <c>catalog</c> value echoed in each subscription's context.</summary>
    public required string Catalog { get; init; }

    /// <summary>Gets the saved marketplace searches, one pipeline and one subscription each.</summary>
    public required IReadOnlyList<MarketplaceSearch> Searches { get; init; }

    /// <summary>Gets how often an enabled capture schedule reads each search.</summary>
    public TimeSpan CaptureEvery { get; init; } = TimeSpan.FromHours(2);

    /// <summary>Gets how often an enabled check schedule re-checks known ads.</summary>
    public TimeSpan CheckEvery { get; init; } = TimeSpan.FromHours(24);

    /// <summary>Gets the time zone schedules are declared in.</summary>
    public string TimeZone { get; init; } = "Asia/Tashkent";

    /// <summary>Gets the budget of one run of a search's pipeline.</summary>
    /// <remarks>A run's page count includes every ad detail it reads, so <c>MaxPages</c> is the items plus a few search
    /// pages; <c>MaxItems</c> is what bounds a run. An OLX search page weighs about 2 MB.</remarks>
    public PipelineLimits Limits { get; init; } = new()
    {
        MaxPages = 64, MaxItems = 60, MaxRequests = 70, MaxBytes = 160_000_000, MaxDuration = TimeSpan.FromMinutes(20), MaxProbes = 100,
    };
}

/// <summary>Represents a saved marketplace search.</summary>
/// <param name="Key">The search's stable key inside its profile, echoed as the subscription's <c>search</c> context.</param>
/// <param name="Name">The pipeline's display name.</param>
/// <param name="Url">The complete public search URL the pipeline starts from, on its site's host.</param>
/// <param name="Site">The marketplace the URL belongs to; searches on one site share its source.</param>
public sealed record MarketplaceSearch(string Key, string Name, string Url, MarketplaceSite Site);

/// <summary>Represents a marketplace site and its post publisher.</summary>
/// <param name="Key">The site's publisher key.</param>
/// <param name="Host">The host the source reads, as its URLs name it.</param>
/// <param name="Name">The source's display name in the console.</param>
/// <param name="PostPublisher">The publisher's name.</param>
/// <param name="Description">The publisher's description.</param>
/// <param name="CheckPolicy">Whether the provisioner declares a check schedule for the site's source: <c>web-direct</c> declares one and
/// <c>none</c> none. A provisioner setting; the post source names no check policy.</param>
/// <param name="IsImportOnly">Whether listings arrive from an operator or an authorized feed.</param>
/// <param name="ReadMethod">How the site's own reader reads it.</param>
public sealed record MarketplaceSite(string Key, string Host, string Name, string PostPublisher, string Description,
    string CheckPolicy = "web-direct",
    bool IsImportOnly = false,
    PostSourceReadMethod ReadMethod = PostSourceReadMethod.Page)
{
    /// <summary>Gets the suffix of the site's source key, <c>{site key}_{suffix}</c>.</summary>
    /// <remarks>A host with an import-only source and a collected one gives each its own suffix, so the two keys differ.</remarks>
    public string SourceKeySuffix { get; init; } = "website";

    /// <summary>Gets OLX Uzbekistan, shown in the console as OLX.</summary>
    public static MarketplaceSite Olx { get; } = new("olx_uz", "www.olx.uz", "OLX", "OLX",
        "OLX Uzbekistan, a classifieds marketplace whose public category and search listings the source reads.");
    /// <summary>Gets Joymee's public listing API.</summary>
    public static MarketplaceSite Joymee { get; } = new("joymee_uz", "api.joymee.uz", "Joymee", "Joymee",
        "Joymee, a marketplace whose public listing API the source reads.", "none",
        ReadMethod: PostSourceReadMethod.Api);
    /// <summary>Gets Realting's public Tashkent sale and long-term rental catalogs.</summary>
    public static MarketplaceSite Realting { get; } = new("realting_uz", "realting.uz", "Realting", "Realting",
        "Realting, a real estate site with public Tashkent sale and long-term rental catalogs.", "none");
    /// <summary>Gets Realt24's public Tashkent apartment rent and sale catalogs.</summary>
    public static MarketplaceSite Realt24 { get; } = new("realt24_uz", "realt24.uz", "Realt24", "Realt24",
        "Realt24, a real estate site with public Tashkent apartment rent and sale catalogs.", "none");
    /// <summary>Gets SalomUy's public Tashkent resale apartment catalog.</summary>
    public static MarketplaceSite SalomUy { get; } = new("salomuy_uz", SalomUySourceAdapter.Host, "SalomUy", "SalomUy",
        "SalomUy, a real estate site with a public Tashkent resale apartment catalog.", "none");
    /// <summary>Gets Immo's public Tashkent apartment sale and new-build complex catalogs.</summary>
    public static MarketplaceSite Immo { get; } = new("immo_uz", "immo.uz", "Immo", "Immo",
        "Immo, a real estate site with public Tashkent apartment sale and new-build complex catalogs.", "none");
    /// <summary>Gets Etagi's public Tashkent apartment sale and rent catalogs.</summary>
    public static MarketplaceSite Etagi { get; } = new("etagi_tashkent", "tashkent.etagi.com", "Etagi", "Etagi",
        "Etagi, a real estate agency site with public Tashkent apartment sale and rent catalogs.", "none");
    /// <summary>Gets HATA's public Tashkent long-term apartment rental catalog.</summary>
    public static MarketplaceSite Hata { get; } = new("hata_uz", "hata.uz", "HATA", "HATA",
        "HATA, a real estate site with a public Tashkent long-term apartment rental catalog.", "none");
    /// <summary>Gets Uybor's public Tashkent apartment rent and sale listing API.</summary>
    public static MarketplaceSite Uybor { get; } = new("uybor_uz", "api.uybor.uz", "Uybor", "Uybor",
        "Uybor, a real estate site whose public Tashkent apartment rent and sale listing API the source reads.", "none",
        ReadMethod: PostSourceReadMethod.Api);
    /// <summary>Gets the restricted BirBir import source.</summary>
    public static MarketplaceSite BirBir { get; } = new("birbir_uz", BirBirSourceAdapter.Host, "BirBir", "BirBir",
        "BirBir, a classifieds marketplace whose listings arrive by restricted import and by direct collection.", "none", IsImportOnly: true);
    /// <summary>Gets BirBir's direct collection source.</summary>
    public static MarketplaceSite BirBirCollection { get; } = BirBir with { IsImportOnly = false, SourceKeySuffix = "collection" };
    /// <summary>Gets the Domtut rental import source.</summary>
    public static MarketplaceSite Domtut { get; } = new("domtut_uz", "domtut.uz", "Domtut rentals", "Domtut",
        "Domtut, a rental listings site whose rentals arrive by import.", "none", IsImportOnly: true);
}
