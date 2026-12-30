using WoD.Sdk.Beta.Be.Scfd.Runs;

namespace WoD.Sdk.Beta.Be.Scfd.Hosting.Realtime;

/// <summary>Tells a console that a run changed; it is a hint, so the console reads the run over REST.</summary>
/// <param name="RunId">The run that changed.</param>
/// <param name="PipelineId">The pipeline the run executes.</param>
/// <param name="ContentSourceId">The content source the pipeline reads.</param>
/// <param name="Status">The run's latest status within the coalescing window.</param>
public sealed record RunChangedMessage(
    Guid RunId,
    Guid PipelineId,
    Guid ContentSourceId,
    RunStatus Status);
