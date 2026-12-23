using System.Text.Json;

namespace WoD.Sdk.Beta.Be.Scfd.Extraction;

/// <summary>Represents the base envelope <c>wod.post.v1</c>: what extraction makes of one capture.</summary>
/// <remarks>A missing value is null or empty, never a default; text stays in the source language.</remarks>
public sealed record PostEnvelope
{
    /// <summary>Gets the envelope's schema identifier.</summary>
    public string Schema { get; init; } = PostEnvelopeConstants.Schema;

    /// <summary>Gets what the post is.</summary>
    public PostType? Type { get; init; }

    /// <summary>Gets the title, verbatim; null for channel posts, never generated.</summary>
    public string? Title { get; init; }

    /// <summary>Gets the post's text.</summary>
    /// <remarks>Text uses Unicode NFC with HTML flattened.</remarks>
    public string? Text { get; init; }

    /// <summary>Gets who published the post.</summary>
    public PostAuthor? Author { get; init; }

    /// <summary>Gets when the post was published, not when its event happens.</summary>
    public PostTimestamp? PostedAt { get; init; }

    /// <summary>Gets the post's language and script.</summary>
    public PostLanguage? Language { get; init; }

    /// <summary>Gets the post's media.</summary>
    public IReadOnlyList<PostMedia> Media { get; init; } = [];

    /// <summary>Gets the links the post contains.</summary>
    public IReadOnlyList<PostLink> Links { get; init; } = [];

    /// <summary>Gets where the post is about.</summary>
    public PostLocation? Location { get; init; }

    /// <summary>Gets the prices the post states.</summary>
    public IReadOnlyList<PostPrice> Prices { get; init; } = [];

    /// <summary>Gets the dates the post states.</summary>
    public IReadOnlyList<PostDate> Dates { get; init; } = [];

    /// <summary>Gets the contact points the post gives.</summary>
    public IReadOnlyList<PostContact> Contacts { get; init; } = [];

    /// <summary>Gets the publisher's original labels, before mapping into the shared tag vocabulary.</summary>
    public IReadOnlyList<string> SourceTags { get; init; } = [];

    /// <summary>Gets the tags from the shared vocabulary.</summary>
    public IReadOnlyList<PostTag> Tags { get; init; } = [];

    /// <summary>Gets a snapshot of the post's counters.</summary>
    public PostEngagement? Engagement { get; init; }

    /// <summary>Gets one namespace per kind of extra reading, such as <c>listing</c> or <c>schemaOrg</c>.</summary>
    public IReadOnlyDictionary<string, JsonElement> Extras { get; init; } = new Dictionary<string, JsonElement>();

    /// <summary>Gets where each field came from, by field name.</summary>
    public IReadOnlyDictionary<string, FieldSource> FieldSources { get; init; } = new Dictionary<string, FieldSource>();

    /// <summary>Gets the event's format type, if known.</summary>
    public string? FormatType { get; init; }

    /// <summary>Gets the flags, such as <c>low_confidence</c> or <c>ai_skipped:{gate}</c>.</summary>
    public IReadOnlyList<string> Flags { get; init; } = [];

    /// <summary>Gets what extraction ran.</summary>
    public required ExtractionStamp Extraction { get; init; }
}
