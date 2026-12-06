namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Subjects.ReadProjections;

/// <summary>Represents one event subject the match lookup reads: its candidate for the advisor, when it last changed and
/// how close its name scored to the post's.</summary>
internal sealed record EventMatchReadProjection(EventMatchCandidate Candidate, DateTimeOffset UpdatedAt, double NameScore);
