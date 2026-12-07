namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects.Models;

/// <summary>Represents an event match candidate with its recency and name similarity score.</summary>
internal sealed record EventMatchModel
{
    /// <summary>Gets the candidate event subject.</summary>
    public required EventMatchCandidate Candidate { get; init; }

    /// <summary>Gets when the subject last changed.</summary>
    public required DateTimeOffset UpdatedAt { get; init; }

    /// <summary>Gets how close the subject's name scored to the post's, from 0 to 1.</summary>
    public required double NameScore { get; init; }
}
