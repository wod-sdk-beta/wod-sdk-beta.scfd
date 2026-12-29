using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Localization;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Craftfair;

/// <summary>Declares the public Hunarmand event directory and its individual calls.</summary>
public sealed partial class CraftfairSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    private static readonly LocalizedText Name = ScfdLocalizedText.Of("Hunarmand event directory",
        ru: "Каталог мероприятий Hunarmand",
        uz: "Hunarmand tadbirlar katalogi");

    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source) => new()
    {
        DisplayName = Name,
        Message = ContentSourceTexts.CheckedDuringRuns,
        ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
    };

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) =>
        [new(ContentSourceTexts.Events, $"https://{source.Url?.IdnHost}/events?lang=en", "en")
            { Key = "events", IsRestrictedToPath = false }];

    /// <inheritdoc />
    public string Key => "craftfair-uz";
    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source) =>
        source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost is "craftfair.uz" or "www.craftfair.uz";
    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source) => new()
    {
        Steps =
        [
            new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = new() { MinDelay = TimeSpan.FromSeconds(2) } },
            new() { Key = "detail", RoleType = StepRoleType.Detail, Requires = new() { MinDelay = TimeSpan.FromSeconds(2) } },
            new() { Key = "check", RoleType = StepRoleType.Check, Requires = new() { MinDelay = TimeSpan.FromSeconds(2) } },
        ],
        Plans = new Dictionary<WorkType, IReadOnlyList<string>>
        {
            [WorkType.Capture] = ["enumerate", "detail"], [WorkType.PostPreviewCapture] = ["enumerate", "detail"],
            [WorkType.Sweep] = ["enumerate", "detail"], [WorkType.Refresh] = ["detail"],
            [WorkType.Link] = ["detail"], [WorkType.Check] = ["check"],
        },
    };
}
