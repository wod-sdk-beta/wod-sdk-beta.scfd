using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Testing.Registration;

/// <summary>Answers a pipeline's rules for the fake registry: the named processors, and every cadence falls due.</summary>
/// <param name="processorKeys">The keys of the processors the host registers beside the default one.</param>
internal sealed class FakePipelineCapabilities(ICollection<string> processorKeys) : IPipelineCapabilities
{
    /// <inheritdoc />
    public bool HasProcessor(string key)
    {
        return processorKeys.Contains(key);
    }

    /// <inheritdoc />
    public bool HasSlot(ScheduleDeclaration schedule)
    {
        return true;
    }
}
