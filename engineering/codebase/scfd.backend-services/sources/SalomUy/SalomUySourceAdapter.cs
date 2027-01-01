using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.SalomUy;

/// <summary>Declares SalomUy's public Tashkent resale apartment catalog.</summary>
public sealed partial class SalomUySourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <summary>Holds the adapter's stable key.</summary>
    public const string ContentSourceKey = "salomuy-uz";

    /// <summary>Holds the host of SalomUy's resale market.</summary>
    public const string Host = "ikkilamchi.salomuy.uz";

    internal const string CatalogPath = "/ru/tashkent/prodazha/kvartira";
    internal const string ListingPath = "/ru/prodazha/kvartira/";

    /// <summary>Holds the public Tashkent apartment sale catalog.</summary>
    public const string SaleCatalog = "https://" + Host + CatalogPath;

    /// <inheritdoc />
    public string Key => ContentSourceKey;

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost == Host;
    }

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source)
    {
        return new()
        {
            DisplayName = "SalomUy",
            Message = "Reads the public Tashkent resale apartment catalog and listing details.",
            ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = SalomUyListingFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source)
    {
        return
        [
            new("Tashkent resale apartments", SaleCatalog, "ru")
            {
                Key = "apartments-sale",
                IsRestrictedToPath = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
        ];
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        var pacing = new StepRequirements { MinDelay = TimeSpan.FromSeconds(5) };

        return new()
        {
            Steps =
            [
                new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = pacing },
                new() { Key = "detail", RoleType = StepRoleType.Detail, Requires = pacing },
            ],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>>
            {
                [WorkType.Capture] = ["enumerate", "detail"],
                [WorkType.PostPreviewCapture] = ["enumerate", "detail"],
                [WorkType.Sweep] = ["enumerate", "detail"],
            },
        };
    }
}
