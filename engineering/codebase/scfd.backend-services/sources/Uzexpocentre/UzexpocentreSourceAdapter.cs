using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;

namespace WoW.Two.Sdk.Beta.Be.ScfdAdapters.Uzexpocentre;

/// <summary>Reads the venue's explicit exhibition calendar without assuming future recurrence.</summary>
public sealed class UzexpocentreSourceAdapter : ISourceAdapter, ISourceConfigurationProvider, ISourceSectionCatalog
{
    /// <inheritdoc />
    public SourceConfigurationModel DescribeConfiguration(SourceModel source) => new()
    {
        DisplayName = "Uzexpocentre exhibitions",
        Message = "The source adapter is installed. Remote access is evaluated during each run.",
        ScopeSchema = SourceScopeSchemas.Catalog(Sections(source)),
    };

    /// <inheritdoc />
    public IReadOnlyList<SourceSectionDefinition> Sections(SourceModel source) =>
        [new("Venue calendar", $"https://{source.Handle}/en/menu/krgazmalar-rezhasi", "en")
            { Key = "calendar", RestrictToPath = false, RegisterPassivePipeline = false }];

    /// <inheritdoc />
    public string Key => "uzexpocentre-uz";
    /// <inheritdoc />
    public SourceFamily Family => SourceFamily.Site;
    /// <inheritdoc />
    public bool Serves(SourceModel source) => source.Family == Family && source.Handle is "uzexpocentre.uz" or "www.uzexpocentre.uz";
    /// <inheritdoc />
    public AdapterDescriptor Describe(SourceModel source) => new()
    {
        // Every row's URL is the calendar itself, so refreshing, linking or checking one row would re-read the whole
        // calendar; the calendar is only enumerated.
        Steps = [new() { Key = "enumerate", Role = StepRole.Enumerate, Requires = new() { MinDelay = TimeSpan.FromSeconds(2) } }],
        Plans = new Dictionary<WorkKind, IReadOnlyList<string>>
        {
            [WorkKind.Capture] = ["enumerate"], [WorkKind.PostPreviewCapture] = ["enumerate"], [WorkKind.Sweep] = ["enumerate"],
        },
    };
}
