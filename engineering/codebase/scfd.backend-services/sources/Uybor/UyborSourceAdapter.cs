using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Uybor;

/// <summary>Declares Uybor's public Tashkent apartment rent and sale catalogs, read from its listing API.</summary>
public sealed class UyborSourceAdapter : ISourceAdapter, IPostSourceConfigurationProvider, IPostSourceSectionCatalog
{
    /// <summary>The public host serving the JSON catalog.</summary>
    public const string Host = "api.uybor.uz";

    /// <summary>The public site whose ad pages the captures link to.</summary>
    public const string PublicHost = "uybor.uz";

    internal const string Path = "/api/v1/listings";
    internal const int PageSize = 20;

    /// <summary>The first page of the Tashkent apartment rent catalog, newest first.</summary>
    public const string RentCatalog =
        "https://" + Host + Path + "?operationType__eq=rent&category__eq=7&region__eq=13&limit=20&page=1";

    /// <summary>The first page of the Tashkent apartment sale catalog, newest first.</summary>
    public const string SaleCatalog =
        "https://" + Host + Path + "?operationType__eq=sale&category__eq=7&region__eq=13&limit=20&page=1";

    /// <inheritdoc />
    public string Key => "uybor-uz";

    /// <inheritdoc />
    public PostSourceFamily Family => PostSourceFamily.Site;

    /// <inheritdoc />
    public bool CanServe(PostSourceModel source)
    {
        return PostSourceSpecLegacy.IsWeb(source.Family) && source.Handle == Host;
    }

    /// <inheritdoc />
    public PostSourceConfigurationModel DescribeConfiguration(PostSourceModel source)
    {
        return new()
        {
            DisplayName = "Uybor",
            Message = "Reads the public Tashkent apartment rent and sale catalogs from Uybor's listing API.",
            ScopeSchema = PostSourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = UyborSourceFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    /// <remarks>Each catalog implies <c>listing</c> and <c>real-estate/apartments</c>, as Realt24's do, so a post it supplies is
    /// tagged in code, not by a model.</remarks>
    public IReadOnlyList<PostSourceSectionDefinition> Sections(PostSourceModel source)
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
    /// <remarks>Each catalog item already carries the whole listing, photos included, while the API's single-listing
    /// response leaves the photos out, so the catalog page is both the enumeration and the capture.</remarks>
    public AdapterDescriptor Describe(PostSourceModel source)
    {
        var requirements = new StepRequirements { MinDelay = TimeSpan.FromSeconds(3) };
        return new()
        {
            Steps = [new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = requirements }],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>>
            {
                [WorkType.Capture] = ["enumerate"],
                [WorkType.PostPreviewCapture] = ["enumerate"],
                [WorkType.Sweep] = ["enumerate"],
            },
        };
    }
}
