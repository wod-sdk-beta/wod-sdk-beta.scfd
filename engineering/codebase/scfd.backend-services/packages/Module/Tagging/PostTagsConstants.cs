namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Holds the names the post-tags pass shares with hosts, prompts and subscribers.</summary>
public static class PostTagsConstants
{
    /// <summary>The shared AI use case, versioned, whose prompt the operator registers.</summary>
    public const string UseCase = "post-tags";

    /// <summary>The post work kind in <c>scfd.post_work</c>.</summary>
    public const string WorkKind = "post-tags";

    /// <summary>The eval subject prefix: <c>scfd:post:{id}@{revision}</c>.</summary>
    public const string SubjectPrefix = "scfd:post:";

    /// <summary>Holds the maximum number of posts one backfill queues.</summary>
    public const int MaxBackfill = 100_000;

    /// <summary>The host configuration section of <see cref="PostTagsOptions"/>.</summary>
    public const string SectionName = "Scfd:Processing:Tags";

    /// <summary>The model route used when the host names none.</summary>
    public const string DefaultModel = "anthropic/claude-haiku-5-5";

    /// <summary>The <c>PostEnvelope.Extras</c> namespace the pass writes, holding <c>titleEn</c>.</summary>
    public const string ExtrasNamespace = "postTags";

    /// <summary>The tag prefix of the subject type: <c>type:event</c>, <c>type:listing</c>, <c>type:none</c>.</summary>
    public const string TypeTagPrefix = "type:";

    /// <summary>The tag prefix of a taxonomy node, such as <c>domain:style-fashion/womens-fashion</c>.</summary>
    public const string DomainTagPrefix = "domain:";

    /// <summary>The tag prefix of an open English topic: <c>topic:textile</c>.</summary>
    public const string TopicTagPrefix = "topic:";

    /// <summary>The versioned rule that writes the tags a source section implies, as their <c>version</c>.</summary>
    internal const string SectionRule = "section-implied@1";

    /// <summary>The <c>prompt_hash</c> prefix of a row a rule wrote: <c>rule:</c> and the rule.</summary>
    internal const string RuleHashPrefix = "rule:";

    /// <summary>The tag prefix of the answer's timeframe, such as <c>timeframe:upcoming</c>.</summary>
    public const string TimeframeTagPrefix = "timeframe:";
}
