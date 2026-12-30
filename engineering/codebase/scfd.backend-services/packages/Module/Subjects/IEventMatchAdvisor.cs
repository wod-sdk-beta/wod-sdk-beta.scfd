namespace WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

/// <summary>Uses a post's evidence and a scoped read-only lookup to resolve an uncertain event identity.</summary>
public interface IEventMatchAdvisor
{
    /// <summary>Advises on series identity; the resolver validates the decision and owns occurrence matching.</summary>
    Task<EventMatchDecision?> AdviseAsync(
        EventMatchEvidence evidence,
        Func<string?, CancellationToken, Task<IReadOnlyList<EventMatchCandidate>>> lookup,
        CancellationToken cancellationToken);
}

/// <summary>Represents a post's evidence about an organized event.</summary>
public sealed record EventMatchEvidence(
    string? Name,
    string? OriginalName,
    string? Organizer,
    string? Venue,
    string? City,
    string? Format,
    string? Edition,
    string? RegistrationUrl,
    string Role,
    string? StartsOn,
    string? EndsOn,
    string Text);

/// <summary>Represents a candidate event series and its closest recorded occurrence.</summary>
public sealed record EventMatchCandidate(
    Guid SubjectId,
    string Name,
    IReadOnlyList<string> Aliases,
    string? Organizer,
    string? Venue,
    string? City,
    string? Format,
    string? StartsOn,
    string? EndsOn,
    string Evidence);

/// <summary>Represents an event identity recommendation.</summary>
public sealed record EventMatchDecision(string Decision, Guid? SubjectId);

internal sealed record EventMatchSuggestion(
    EventMatchDecision Decision,
    byte[] ContentHash,
    DateTimeOffset AnswerUpdatedAt,
    DateTimeOffset? SubjectUpdatedAt);
