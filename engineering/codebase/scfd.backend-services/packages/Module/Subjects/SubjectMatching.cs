using WoD.Sdk.Beta.Be.Scfd.Module.Subjects.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Refers to what a match decides: a new subject, a known one, or one too weak or too close to call.</summary>
internal enum SubjectDecisionType { Create, Bind, Weak, Ambiguous }

/// <summary>Represents a stored subject a post may be about, with its runs and how well it fits, 0 to 1.</summary>
internal sealed record SubjectCandidate(
    SubjectEntity Subject,
    List<OccurrenceEntity> Occurrences,
    double Score);

/// <summary>Represents what a match decided, and the candidate it is about unless the post makes a new subject.</summary>
internal sealed record SubjectDecision(SubjectDecisionType Type, SubjectCandidate? Candidate);

/// <summary>Decides which of the scored candidates a post is about.</summary>
/// <remarks>Described in <c>engineering/development/subjects.md</c>.</remarks>
internal static class SubjectMatching
{
    /// <summary>Picks the best candidate; among close ones, the subject the post is bound to.</summary>
    internal static SubjectDecision Decide(
        List<SubjectCandidate> scored,
        HashSet<Guid> bound,
        SubjectOptions options)
    {
        var ordered = scored.OrderByDescending(candidate => candidate.Score).ThenByDescending(candidate => bound.Contains(candidate.Subject.Id))
            .ThenByDescending(candidate => candidate.Subject.LastSeenAt).ToList();

        if (ordered.Count == 0 || ordered[0].Score < options.CandidateFloor)
            return new(SubjectDecisionType.Create, null);

        var best = ordered[0];

        if (best.Score < options.MinMatchConfidence)
            return new(SubjectDecisionType.Weak, best);

        var close = ordered.Where(candidate => candidate.Score >= options.MinMatchConfidence
            && best.Score - candidate.Score < options.AmbiguityMargin).ToList();

        if (close.FirstOrDefault(candidate => bound.Contains(candidate.Subject.Id)) is { } sticky)
            return new(SubjectDecisionType.Bind, sticky);

        return close.Count > 1 ? new(SubjectDecisionType.Ambiguous, best) : new(SubjectDecisionType.Bind, best);
    }

    /// <summary>Whether a subject shares a tier-1 domain with the post's nodes; unknown never rules out.</summary>
    internal static bool HasDomainOverlap(IReadOnlyList<PostTagsDomain> domains, string? primary)
    {
        if (string.IsNullOrEmpty(primary) || domains.Count == 0)
            return true;

        string top = Top(primary);
        return domains.Any(domain => Top(domain.Node) == top);
    }

    private static string Top(string node)
    {
        return node.Split('/', 2)[0];
    }

    /// <summary>Rounds a score to the confidence a relation or a flag keeps.</summary>
    internal static decimal Confidence(double score)
    {
        return Math.Round((decimal)Math.Clamp(score, 0, 1), 3, MidpointRounding.AwayFromZero);
    }
}
