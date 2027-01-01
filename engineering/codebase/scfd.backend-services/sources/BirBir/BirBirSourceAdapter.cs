using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.BirBir;

/// <summary>Declares BirBir's rental collection and its listing schema.</summary>
public sealed partial class BirBirSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <summary>Holds the marketplace host.</summary>
    public const string Host = "birbir.uz";

    /// <summary>Holds the query-free Tashkent apartment rental category.</summary>
    public const string RentalCatalog = "https://birbir.uz/ru/tashkent/cat/nedvizhimost/arenda/kvartiry";

    /// <inheritdoc />
    public string Key => "birbir-uz";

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
            DisplayName = "BirBir",
            ReadinessType = CanCollect(source) ? ContentSourceReadinessType.Ready : ContentSourceReadinessType.ConfigurationRequired,
            Message = CanCollect(source) ? "Collection starts from the published rental category."
                : "Register BirBir as a readable site source with robots enabled.",
            ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
            SourceFieldsSchema = BirBirSourceFields.JsonSchema,
        };
    }

    /// <inheritdoc />
    /// <remarks>Implies <c>listing</c> and <c>real-estate/apartments</c>, so its posts are tagged in code.</remarks>
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source)
    {
        return IsCollected(source)
            ? [new(ContentSourceTexts.TashkentApartmentRentals, RentalCatalog, "ru")
                {
                    Key = "apartments-rent", IsRestrictedToPath = false,
                    ImpliedTags = new SectionImpliedTags("listing", "real-estate/apartments"),
                }]
            : [];
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        if (!CanCollect(source))
            return new() { Steps = [], Plans = new Dictionary<WorkType, IReadOnlyList<string>>() };

        var pacing = new StepRequirements { MinDelay = TimeSpan.FromSeconds(3) };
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
                [WorkType.Link] = ["detail"],
            },
        };
    }

    // An import-only source is a web source at /import: submitted listings reach it, the reader does not.
    private static bool IsCollected(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.AbsolutePath != ContentSourceImportConstants.Path;
    }

    private static bool CanCollect(ContentSourceModel source)
    {
        return IsCollected(source) && source.RobotsPolicyType == RobotsPolicyType.Obey;
    }
}
