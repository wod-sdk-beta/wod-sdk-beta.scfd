using System.Text.Json.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Serialization;
using WoW.Two.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Represents the tag and source criteria for a selector subscription.</summary>
public sealed record SubscriptionSelector
{
    /// <summary>Gets the subject types a post must carry (<c>event</c>, <c>listing</c>); empty means no type clause.</summary>
    [JsonConverter(typeof(EnumNameListConverter<SubjectType>))]
    public IReadOnlyList<SubjectType> SubjectTypes { get; init; } = [];

    /// <summary>Gets the domain includes, any of which admits a post (OR with <see cref="Topics"/>).</summary>
    public IReadOnlyList<SelectorDomain> Domains { get; init; } = [];

    /// <summary>Gets the topic terms, matched as whole hyphen tokens, any of which admits a post (OR with
    /// <see cref="Domains"/>).</summary>
    public IReadOnlyList<string> Topics { get; init; } = [];

    /// <summary>Gets the domain keys that veto a post tagged at or under them.</summary>
    public IReadOnlyList<string> ExcludeDomains { get; init; } = [];

    /// <summary>Gets the topic terms that veto a post carrying a topic that matches them.</summary>
    public IReadOnlyList<string> ExcludeTopics { get; init; } = [];

    /// <summary>Gets the timeframes (<c>upcoming</c>, <c>ongoing</c>, <c>past</c>, <c>evergreen</c>, <c>unsure</c>) that
    /// veto a post whose <c>timeframe:</c> tag names one. A post without that tag is not vetoed, and never pending.</summary>
    [JsonConverter(typeof(EnumNameListConverter<PostTimeframeType>))]
    public IReadOnlyList<PostTimeframeType> ExcludeTimeframes { get; init; } = [];

    /// <summary>Gets the sources the post must come from; empty includes mean the whole container.</summary>
    public SelectorPostSources PostSources { get; init; } = new();
}

/// <summary>Represents one domain include: a taxonomy node and the descendants that do not count.</summary>
public sealed record SelectorDomain
{
    /// <summary>Gets the taxonomy node included by the selector.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the excluded descendant keys of the included node.</summary>
    public IReadOnlyList<string> Except { get; init; } = [];
}

/// <summary>Represents the source clause of a selector: which links of a post count.</summary>
public sealed record SelectorPostSources
{
    /// <summary>Gets the refs a link must match; empty means every link of the container.</summary>
    public IReadOnlyList<SelectorPostSourceRef> Include { get; init; } = [];

    /// <summary>Gets the refs that remove a link; an excluded link never counts, even when an include matches it.</summary>
    public IReadOnlyList<SelectorPostSourceRef> Exclude { get; init; } = [];
}

/// <summary>Represents a reference to a post publisher, post source or pipeline section.</summary>
public sealed record SelectorPostSourceRef
{
    /// <summary>Gets the post publisher the link's source belongs to.</summary>
    public Guid? PostPublisherId { get; init; }

    /// <summary>Gets the source the link belongs to.</summary>
    public Guid? PostSourceId { get; init; }

    /// <summary>Gets the pipeline whose source and path scope the link must fall in.</summary>
    public Guid? PipelineId { get; init; }

    /// <summary>Gets the event context defaults associated with this reference.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>();
}
