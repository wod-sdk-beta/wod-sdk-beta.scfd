namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Collection;

/// <summary>Represents what a failed read saw: the answer's status, the URL that answered and a diagnostic message.</summary>
public sealed record SourceFailureEvidence
{
    /// <summary>Gets the HTTP status of the answer; <see langword="null"/> when there is no document.</summary>
    public int? HttpStatus { get; init; }

    /// <summary>Gets the URL that answered, after redirects; <see langword="null"/> when there is no document.</summary>
    public Uri? FinalUrl { get; init; }

    /// <summary>Gets the read's diagnostic message.</summary>
    public string? Message { get; init; }
}
