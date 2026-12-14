using System.Text.Json.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;

namespace WoD.Sdk.Beta.Be.Scfd.Delivery;

/// <summary>Represents the tag and source criteria for a selector subscription.</summary>
public sealed record SubscriptionSelector
{
    /// <summary>Gets the subject types a post must carry, such as <c>event</c>; empty means no type clause.</summary>
    [JsonConverter(typeof(EnumNameListConverter<SubjectType>))]
    public IReadOnlyList<SubjectType> SubjectTypes { get; init; } = [];

    /// <summary>Gets the domain includes, any of which admits a post (OR with <see cref="Topics"/>).</summary>
    public IReadOnlyList<SelectorDomain> Domains { get; init; } = [];

    /// <summary>Gets the topic terms, matched as whole hyphen tokens, any of which admits a post.</summary>
    public IReadOnlyList<string> Topics { get; init; } = [];

    /// <summary>Gets the domain keys that veto a post tagged at or under them.</summary>
    public IReadOnlyList<string> ExcludeDomains { get; init; } = [];

    /// <summary>Gets the topic terms that veto a post carrying a topic that matches them.</summary>
    public IReadOnlyList<string> ExcludeTopics { get; init; } = [];

    /// <summary>Gets the timeframes that veto a post whose <c>timeframe:</c> tag names one.</summary>
    /// <remarks>A post without that tag is never vetoed and never pending.</remarks>
    [JsonConverter(typeof(EnumNameListConverter<PostTimeframeType>))]
    public IReadOnlyList<PostTimeframeType> ExcludeTimeframes { get; init; } = [];

    /// <summary>Gets the sources the post must come from; empty includes mean the whole container.</summary>
    public SelectorContentSources ContentSources { get; init; } = new();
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
public sealed record SelectorContentSources
{
    /// <summary>Gets the refs a link must match; empty means every link of the container.</summary>
    public IReadOnlyList<SelectorContentSourceRef> Include { get; init; } = [];

    /// <summary>Gets the refs that remove a link, even one an include matches.</summary>
    public IReadOnlyList<SelectorContentSourceRef> Exclude { get; init; } = [];
}

/// <summary>Represents a reference to a content publisher, content source or pipeline section.</summary>
public sealed record SelectorContentSourceRef
{
    /// <summary>Gets the content publisher the link's source belongs to.</summary>
    public Guid? ContentPublisherId { get; init; }

    /// <summary>Gets the source the link belongs to.</summary>
    public Guid? ContentSourceId { get; init; }

    /// <summary>Gets the pipeline whose source and path scope the link must fall in.</summary>
    public Guid? PipelineId { get; init; }

    /// <summary>Gets the event context defaults associated with this reference.</summary>
    public IReadOnlyDictionary<string, string> Context { get; init; } = new Dictionary<string, string>();
}
