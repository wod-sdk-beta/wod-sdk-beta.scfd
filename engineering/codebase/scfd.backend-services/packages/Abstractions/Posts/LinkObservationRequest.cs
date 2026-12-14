using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace WoD.Sdk.Beta.Be.Scfd.Posts;

/// <summary>Represents an operator's existence observation over the HTTP form.</summary>
public sealed record LinkObservationRequest
{
    /// <summary>Gets the registered source.</summary>
    public required Guid ContentSourceId { get; init; }
    /// <summary>Gets the run that made the observation, when one exists.</summary>
    public Guid? RunId { get; init; }
    /// <summary>Gets the link evidence.</summary>
    public required LinkObservation Observation { get; init; }
}
