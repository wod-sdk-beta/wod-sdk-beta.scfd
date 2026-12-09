using System.Text.Json;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

/// <summary>Represents a captured observation of a post from one source.</summary>
public sealed record Capture
{
    /// <summary>Gets the link's identity within its source.</summary>
    public required string ExternalKey { get; init; }

    /// <summary>Gets the link's canonical URL.</summary>
    public required string Url { get; init; }

    /// <summary>Gets the URL that was requested.</summary>
    public required string RequestUrl { get; init; }

    /// <summary>Gets the URL that answered, after redirects.</summary>
    public required string FinalUrl { get; init; }

    /// <summary>Gets the HTTP status, when the capture came from HTTP.</summary>
    public int? HttpStatus { get; init; }

    /// <summary>Gets when the content was captured (UTC).</summary>
    public required DateTimeOffset CapturedAtUtc { get; init; }

    /// <summary>Gets the media type of <see cref="Body"/>.</summary>
    public string? ContentType { get; init; }

    /// <summary>Gets the body as received.</summary>
    public required ReadOnlyMemory<byte> Body { get; init; }

    /// <summary>Gets the post's normalized content projection.</summary>
    /// <remarks>Includes post content such as text, structured data, media and the edit marker.</remarks>
    public required string ContentProjection { get; init; }

    /// <summary>Gets the link's locale.</summary>
    /// <remarks>Uses BCP 47, including the script where relevant, such as <c>uz-Latn</c> or <c>uz-Cyrl</c>.</remarks>
    public string? Locale { get; init; }

    /// <summary>Gets an exact cross-link key: a forward origin, a declared canonical URL, a JSON-LD <c>@id</c>.</summary>
    public string? OriginKey { get; init; }

    /// <summary>Gets how the link shows its post.</summary>
    public LinkRoleType RoleType { get; init; } = LinkRoleType.Primary;

    /// <summary>Gets the external key of the thread root for parts and replies.</summary>
    public string? ParentExternalKey { get; init; }

    /// <summary>Gets when the source says the post was published (UTC).</summary>
    public DateTimeOffset? PublishedAtUtc { get; init; }

    /// <summary>Gets the structured nodes the page carried, such as JSON-LD, as parsed JSON.</summary>
    public IReadOnlyList<JsonElement> Structured { get; init; } = [];

    /// <summary>Gets the media the post references.</summary>
    public IReadOnlyList<CaptureMedia> Media { get; init; } = [];

    /// <summary>Gets the links the post contains.</summary>
    public IReadOnlyList<CaptureLink> Links { get; init; } = [];

    /// <summary>Gets what the reader noticed but tolerated, such as a malformed node.</summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
