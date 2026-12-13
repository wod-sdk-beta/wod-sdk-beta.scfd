using WoD.Sdk.Beta.Be.Eca.Testing.ContentSourceCategories;

namespace Eca.Testing.Tests.Unit;

/// <summary>Runs the category conformance on the sample market's enums.</summary>
public sealed class SampleCategoryConformanceTests : ContentSourceCategoryConformance<SampleExternalCategoryType, SampleInternalCategoryType>
{
    /// <inheritdoc />
    protected override string SnapshotPath => Path.Combine("Snapshots", "sample-external-category-members.txt");
}
