using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Uybor;

/// <summary>Declares Uybor's public Tashkent apartment rent and sale catalogs, read from its listing API.</summary>
public sealed class UyborSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <summary>Holds the public host serving the JSON catalog.</summary>
    public const string Host = "api.uybor.uz";

    /// <summary>Holds the public site that serves the ad pages.</summary>
    public const string PublicHost = "uybor.uz";

    internal const string Path = "/api/v1/listings";
    internal const int PageSize = 20;

    /// <summary>Holds the first page of the Tashkent apartment rent catalog, newest first.</summary>
    public const string RentCatalog =
        "https://" + Host + Path + "?operationType__eq=rent&category__eq=7&region__eq=13&limit=20&page=1";

    /// <summary>Holds the first page of the Tashkent apartment sale catalog, newest first.</summary>
    public const string SaleCatalog =
        "https://" + Host + Path + "?operationType__eq=sale&category__eq=7&region__eq=13&limit=20&page=1";

    /// <inheritdoc />
    public string Key => "uybor-uz";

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
            DisplayName = "Uybor",
            Message = "Reads the public Tashkent apartment rent and sale catalogs from Uybor's listing API.",
            ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = UyborSourceFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    /// <remarks>Each catalog implies <c>listing</c> and <c>real-estate/apartments</c>, tagged in code.</remarks>
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source)
    {
        return
        [
            new("Tashkent apartment rentals", RentCatalog, "und")
            {
                Key = "apartments-rent",
                IsRestrictedToPath = false,
                ShouldRegisterPassivePipeline = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
            new("Tashkent apartment sales", SaleCatalog, "und")
            {
                Key = "apartments-sale",
                IsRestrictedToPath = false,
                ShouldRegisterPassivePipeline = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            },
        ];
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        var requirements = new StepRequirements { MinDelay = TimeSpan.FromSeconds(3) };
        return new()
        {
            Steps = [new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = requirements }],
            // The catalog page enumerates and captures: its items carry the photos.
            Plans = new Dictionary<WorkType, IReadOnlyList<string>>
            {
                [WorkType.Capture] = ["enumerate"],
                [WorkType.PostPreviewCapture] = ["enumerate"],
                [WorkType.Sweep] = ["enumerate"],
            },
        };
    }
}
