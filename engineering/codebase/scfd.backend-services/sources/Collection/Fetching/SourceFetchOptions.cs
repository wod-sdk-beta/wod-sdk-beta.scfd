namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Fetching;

/// <summary>Configures direct fetching without any external transport integration.</summary>
/// <remarks>Defaults, then the code of <c>AddSourceCollection</c>, then the section <see cref="SectionName"/> when the host passes
/// its configuration.</remarks>
public sealed class SourceFetchOptions
{
    /// <summary>The configuration section a product binds: <c>Sources:Fetch</c>.</summary>
    public const string SectionName = "Sources:Fetch";

    /// <summary>Gets or sets the transparent user agent; a product names itself and a contact here.</summary>
    public string UserAgent { get; set; } = "WoW2.Sources/0.1";

    /// <summary>Gets or sets the minimum host gap; registrations require at least two seconds.</summary>
    public TimeSpan MinimumDelay { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>Gets or sets the deadline, including robots and pacing waits.</summary>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(60);

    /// <summary>Gets or sets the maximum uncompressed response size.</summary>
    public int MaximumResponseBytes { get; set; } = 5 * 1024 * 1024;

    /// <summary>Gets or sets the maximum same-host redirects; each hop uses the guarded transport.</summary>
    public int MaximumRedirects { get; set; } = 5;

    /// <summary>Gets or sets how long a successful robots response is cached.</summary>
    public TimeSpan RobotsCacheDuration { get; set; } = TimeSpan.FromHours(24);

    /// <summary>Gets or sets the first refusal pause; repeated refusals widen it, up to one hour.</summary>
    public TimeSpan RefusalBackoff { get; set; } = TimeSpan.FromMinutes(5);
}
