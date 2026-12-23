namespace WoD.Sdk.Beta.Be.Scfd.Module.Tagging;

/// <summary>Holds the settings for post tagging.</summary>
/// <remarks>The pass runs only when <see cref="Enabled"/> is set and the host composes the shared AI module.</remarks>
public sealed class PostTagsOptions
{
    /// <summary>Gets or sets whether post writes queue tagging and the worker runs it.</summary>
    public bool Enabled { get; set; }

    /// <summary>Gets or sets how many characters of the post's text the prompt receives.</summary>
    public int MaxTextChars { get; set; } = 4000;

    /// <summary>Gets or sets the ordered model routes.</summary>
    public string[] Models { get; set; } = [];

    /// <summary>Gets or sets a prompt version to pin; none takes the production label, else the newest.</summary>
    public int? PromptVersion { get; set; }

    /// <summary>Gets or sets how many queued posts one worker pass claims.</summary>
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
