namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Answers what a pipeline's rules ask about the host that will run it.</summary>
internal interface IPipelineCapabilities
{
    /// <summary>Whether a capture processor is registered under a key.</summary>
    /// <param name="key">The processor's key.</param>
    bool HasProcessor(string key);

    /// <summary>Whether a readable row falls due at least once, as if it were enabled.</summary>
    /// <param name="schedule">The row.</param>
    bool HasSlot(ScheduleDeclaration schedule);
}
