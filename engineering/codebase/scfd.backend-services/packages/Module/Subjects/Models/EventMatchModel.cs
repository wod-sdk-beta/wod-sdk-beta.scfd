namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects.Models;

/// <summary>Represents one event subject the match lookup found for a post: its candidate for the advisor, when it last changed
/// and how close its name scored to the post's.</summary>
internal sealed record EventMatchModel
{
    /// <summary>Gets the subject as the advisor reads it.</summary>
    public required EventMatchCandidate Candidate { get; init; }

    /// <summary>Gets when the subject last changed.</summary>
    public required DateTimeOffset UpdatedAt { get; init; }

    /// <summary>Gets how close the subject's name scored to the post's, from 0 to 1.</summary>
    public required double NameScore { get; init; }
}
