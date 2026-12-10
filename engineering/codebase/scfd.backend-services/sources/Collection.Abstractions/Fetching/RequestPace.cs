namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Represents a pipeline's request pacing for a host.</summary>
public sealed record RequestPace
{
    /// <summary>Gets the pipeline's requested gap between request starts.</summary>
    public TimeSpan? Gap { get; init; }
}
