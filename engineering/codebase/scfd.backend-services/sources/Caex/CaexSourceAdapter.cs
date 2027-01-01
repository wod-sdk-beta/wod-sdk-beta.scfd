using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Caex;

/// <summary>Collects the explicitly dated events in the public CAEx calendar.</summary>
public sealed class CaexSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <summary>Holds the adapter's stable key.</summary>
    public const string AdapterKey = "caex-uz";

    internal const string Host = "caexuzbekistan.com";
    internal const string CalendarPath = "/events-calendar";

    /// <inheritdoc />
    public string Key => AdapterKey;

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
            DisplayName = "CAEx venue calendar",
            Message = "Calendar rows supply venue dates, not exhibitor admission. Access is checked on each run.",
            ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source)
    {
        return [new(ContentSourceTexts.VenueCalendar, $"https://{Host}{CalendarPath}/", "und")
            { Key = "calendar", IsRestrictedToPath = false }];
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        return new()
        {
            Steps = [new() { Key = "enumerate", RoleType = StepRoleType.Enumerate, Requires = new() { MinDelay = TimeSpan.FromSeconds(2) } }],
            Plans = new Dictionary<WorkType, IReadOnlyList<string>>
            {
                [WorkType.Capture] = ["enumerate"],
                [WorkType.PostPreviewCapture] = ["enumerate"],
                [WorkType.Sweep] = ["enumerate"],
            },
        };
    }
}
