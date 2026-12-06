using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts.Models;

/// <summary>Represents a link that may be the reference of another: its reading and whether its projection hash equals the checked
/// link's.</summary>
internal sealed record DuplicateCandidateModel
{
    /// <summary>Gets the candidate link.</summary>
    public required Guid LinkId { get; init; }

    /// <summary>Gets the candidate's reading.</summary>
    public required PostEnvelope Envelope { get; init; }

    /// <summary>Gets whether the candidate's projection hash equals the checked link's.</summary>
    public required bool IsExactProjection { get; init; }
}
