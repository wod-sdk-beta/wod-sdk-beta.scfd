using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Joymee;

/// <summary>Declares Joymee's public Tashkent apartment rental search.</summary>
public sealed partial class JoymeeSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <summary>Holds the public host serving the JSON catalog and listings.</summary>
    public const string Host = "api.joymee.uz";
    /// <summary>Holds the current Tashkent apartment rental catalog, sorted by newest.</summary>
    public const string RentCatalog = "https://api.joymee.uz/api/v1/announcement/?deal_type=2&property_type=1&region=59&ordering=newest&page=1&perPagePlain=5";
    internal const string Path = "/api/v1/announcement/";

    /// <inheritdoc />
    public string Key => "joymee-uz";
    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source) => source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost == Host;

    private static readonly LocalizedText Message = ScfdLocalizedText.Of("Reads the public Tashkent long-term apartment rental catalog.",
        ru: "Читает открытый каталог долгосрочной аренды квартир в Ташкенте.",
        uz: "Toshkentdagi uzoq muddatli kvartira ijarasining ochiq katalogini o'qiydi.");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source) => new()
    {
        DisplayName = "Joymee",
        Message = Message,
        ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
        SourceFieldsSchema = JoymeeSourceFields.JsonSchema,
    };

    /// <inheritdoc />
    /// <remarks>Implies <c>listing</c> and <c>real-estate/apartments</c>, so its posts are tagged in code.</remarks>
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) =>
        [new(ContentSourceTexts.TashkentApartmentRentals, RentCatalog, "und")
            {
                Key = "apartments-rent", IsRestrictedToPath = false,
                ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
            }];

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        var requirements = new StepRequirements { MinDelay = TimeSpan.FromSeconds(3) };
        return new()
        {
            Steps =
            [
                new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = requirements },
                new() { Key = "detail", RoleType = StepRoleType.Detail, Requires = requirements },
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
