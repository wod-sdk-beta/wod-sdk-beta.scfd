using WoD.Sdk.Beta.Be.Eca.Testing.ContentSourceCategories;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;

namespace Scfd.Collection.Tests.Unit.Olx;

/// <summary>Runs the category conformance on OLX.uz's categories.</summary>
public sealed class OlxCategoryConformanceTests : ContentSourceCategoryConformance<OlxExternalCategoryType, OlxInternalCategoryType>
{
    /// <inheritdoc />
    protected override string SnapshotPath => Path.Combine("Olx", "Snapshots", "olx-external-category-members.txt");
}
