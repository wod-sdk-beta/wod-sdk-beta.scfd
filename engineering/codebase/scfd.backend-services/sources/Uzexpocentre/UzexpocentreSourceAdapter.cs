using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Uzexpocentre;

/// <summary>Declares the steps that read the venue's explicit exhibition calendar.</summary>
public sealed class UzexpocentreSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source) => new()
    {
        DisplayName = "Uzexpocentre exhibitions",
        Message = "The source adapter is installed. Remote access is evaluated during each run.",
        ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
    };

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) =>
        [new("Venue calendar", $"https://{source.Url?.IdnHost}/en/menu/krgazmalar-rezhasi", "en")
            { Key = "calendar", IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false }];

    /// <inheritdoc />
    public string Key => "uzexpocentre-uz";
    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source) =>
        source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost is "uzexpocentre.uz" or "www.uzexpocentre.uz";
    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source) => new()
    {
        // Every row's URL is the calendar itself, so it is only enumerated, never refreshed or checked per row.
        Steps = [new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = new() { MinDelay = TimeSpan.FromSeconds(2) } }],
        Plans = new Dictionary<WorkType, IReadOnlyList<string>>
        {
            [WorkType.Capture] = ["enumerate"], [WorkType.PostPreviewCapture] = ["enumerate"], [WorkType.Sweep] = ["enumerate"],
        },
    };
}
