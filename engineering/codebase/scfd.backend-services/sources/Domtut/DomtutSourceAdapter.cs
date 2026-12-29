using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Domtut;

/// <summary>Declares Domtut's public catalog, detail, refresh and availability operations.</summary>
public sealed class DomtutSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    private static readonly LocalizedText NewDevelopments = ScfdLocalizedText.Of("New developments",
        ru: "Новостройки",
        uz: "Yangi binolar");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source) => new()
    {
        DisplayName = "Domtut",
        Message = ContentSourceTexts.CheckedDuringRuns,
        ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
    };

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) =>
        [new(NewDevelopments, $"https://{source.Url?.IdnHost}/catalog-nedvijimosty", "ru")
            { Key = "new-developments", IsRestrictedToPath = false }];

    /// <inheritdoc />
    public string Key => "domtut-uz";
    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Other && source.Url is { } url && DomtutUrls.IsHost(url.IdnHost);
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        ArgumentNullException.ThrowIfNull(source);

        var requirements = new StepRequirements { MinDelay = TimeSpan.FromSeconds(3) };
        return new()
        {
            Steps =
            [
                new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = requirements },
                new() { Key = "detail", RoleType = StepRoleType.Detail, Requires = requirements },
                new() { Key = "check", RoleType = StepRoleType.Check, Requires = requirements },
            ],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>>
            {
                [WorkType.Capture] = ["enumerate", "detail"],
                [WorkType.PostPreviewCapture] = ["enumerate", "detail"],
                [WorkType.Sweep] = ["enumerate", "detail"],
                [WorkType.Refresh] = ["detail"],
                [WorkType.Link] = ["detail"],
                [WorkType.Check] = ["check"],
            },
        };
    }
}
