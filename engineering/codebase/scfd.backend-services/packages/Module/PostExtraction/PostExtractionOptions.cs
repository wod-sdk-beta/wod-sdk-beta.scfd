namespace WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;

/// <summary>Holds the settings for Layer 2 post extraction.</summary>
/// <remarks>Queues only for <see cref="Wanted"/> pairs, with the AI module composed and AI-allowed sources.</remarks>
public sealed class PostExtractionOptions
{
    /// <summary>Gets or sets the wanted (subject type, domain) pairs; empty queues nothing.</summary>
    public List<PostExtractionWant> Wanted { get; set; } = [];

    /// <summary>Gets or sets the ordered model routes.</summary>
    public string[] Models { get; set; } = [];

    /// <summary>Gets or sets the prompt version pinned per use case.</summary>
    public Dictionary<string, int> PromptVersions { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Gets or sets how many characters of the post's text the prompt receives.</summary>
    public int MaxTextChars { get; set; } = 6000;

    /// <summary>Gets or sets how many queued extractions one worker pass claims.</summary>
    public int BatchSize { get; set; } = 10;

    /// <summary>Gets or sets how long the worker waits when nothing is due.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>Gets or sets the base retry delay of a failed or unavailable answer; it grows per attempt.</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromMinutes(15);

    /// <summary>Gets or sets how long a claim holds a post; renewed per route, it must outlast one route's call.</summary>
    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>Gets or sets how many invalid answers one text may cost per prompt version from the models in use.</summary>
    /// <remarks>Another model has its own attempts; an answer that came back empty counts, an outage does not.</remarks>
    public int MaxInvalidAnswers { get; set; } = 3;
}
