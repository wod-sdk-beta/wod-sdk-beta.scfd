namespace WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Holds the settings for direct source fetching.</summary>
public sealed class SourceFetchOptions
{
    /// <summary>Holds the configuration section name for source fetching.</summary>
    public const string SectionName = "Sources:Fetch";

    /// <summary>Gets or sets the identifying user agent.</summary>
    public string UserAgent { get; set; } = "WoD.Sources/0.1";

    /// <summary>Gets or sets the minimum interval between requests to a host.</summary>
    public TimeSpan MinimumDelay { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>Gets or sets the deadline, including robots and pacing waits.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Gets the wait for a start at which a fetch is refused: half of <see cref="Timeout"/>.</summary>
    public TimeSpan MaximumStartWait => Timeout / 2;

    /// <summary>Gets or sets the maximum uncompressed response size.</summary>
    public int MaximumResponseBytes { get; set; } = 5 * 1024 * 1024;

    /// <summary>Gets or sets the maximum number of same-host redirects.</summary>
    public int MaximumRedirects { get; set; } = 5;

    /// <summary>Gets or sets how long a successful robots response is cached.</summary>
    public TimeSpan RobotsCacheDuration { get; set; } = TimeSpan.FromHours(24);

    /// <summary>Gets or sets the initial pause duration after a refusal.</summary>
    public TimeSpan RefusalBackoff { get; set; } = TimeSpan.FromMinutes(5);
}
