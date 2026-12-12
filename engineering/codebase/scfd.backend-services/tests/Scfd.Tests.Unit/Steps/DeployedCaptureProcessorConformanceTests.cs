using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Testing.Steps;

namespace Scfd.Tests.Unit.Steps;

/// <summary>Runs <see cref="CaptureProcessorConformance"/> over every processor the deployed host registers.</summary>
public sealed class DeployedCaptureProcessorConformanceTests(DeployedHost host) : CaptureProcessorConformance, IClassFixture<DeployedHost>
{
    /// <inheritdoc />
    protected override IReadOnlyList<ICaptureProcessor> Processors => host.Processors;
}
