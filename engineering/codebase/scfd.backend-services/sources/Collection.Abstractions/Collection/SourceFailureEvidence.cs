namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Collection;

/// <summary>Represents what a failed read saw: the answer's status, URL and a diagnostic message.</summary>
public sealed record SourceFailureEvidence
{
    /// <summary>Gets the HTTP status of the answer; <see langword="null"/> when there is no document.</summary>
    public int? HttpStatus { get; init; }

    /// <summary>Gets the final URL after redirects; <see langword="null"/> when there is no document.</summary>
    public Uri? FinalUrl { get; init; }

    /// <summary>Gets the read's diagnostic message.</summary>
    public string? Message { get; init; }
}
