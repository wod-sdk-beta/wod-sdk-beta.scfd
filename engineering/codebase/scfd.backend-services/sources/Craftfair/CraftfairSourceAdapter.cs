using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace WoD.Sdk.Beta.Be.ScfdAdapters.Craftfair;

/// <summary>Declares the public Hunarmand event directory and its individual calls.</summary>
public sealed partial class CraftfairSourceAdapter : ISourceAdapter, IContentSourceConfigurationProvider, IContentSourceSectionCatalog
{
    /// <inheritdoc />
    public ContentSourceConfigurationModel DescribeConfiguration(ContentSourceModel source)
    {
        return new()
        {
            DisplayName = "Hunarmand event directory",
            Message = ContentSourceTexts.CheckedDuringRuns,
            ScopeSchema = ContentSourceScopeSchemas.Catalog(Sections(source)),
        };
    }

    /// <inheritdoc />
    public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source)
    {
        return [new(ContentSourceTexts.Events, $"https://{source.Url?.IdnHost}/events?lang=en", "en")
            { Key = "events", IsRestrictedToPath = false }];
    }

    /// <inheritdoc />
    public string Key => "craftfair-uz";

    /// <inheritdoc />
    public bool CanServe(ContentSourceModel source)
    {
        return source.PlatformInstanceType == PlatformInstanceType.Other && source.Url?.IdnHost is "craftfair.uz" or "www.craftfair.uz";
    }

    /// <inheritdoc />
    public AdapterDescriptor Describe(ContentSourceModel source)
    {
        return new()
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
}
