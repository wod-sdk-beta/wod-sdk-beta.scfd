namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Sources.Models;

/// <summary>Represents the key of one answer's attempt: the inference log's subject for the post revision it answered, and the
/// attempt's id.</summary>
internal sealed record AttemptKeyModel
{
    /// <summary>Gets the inference log's subject for the post revision.</summary>
    public required string Subject { get; init; }

    /// <summary>Gets the attempt's identifier.</summary>
    public required Guid InferenceId { get; init; }
}
