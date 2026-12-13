using WoD.Sdk.Beta.Be.Testing.Enums;

namespace Be.Testing.Enums.Tests.Unit;

/// <summary>Runs the append-only enum conformance on the sample sizes.</summary>
public sealed class SampleSizeConformanceTests : AppendOnlyEnumConformance<SampleSizeType>
{
    /// <inheritdoc />
    protected override string SnapshotPath => Path.Combine("Snapshots", "sample-size-members.txt");
}
