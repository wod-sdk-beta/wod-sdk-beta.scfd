namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources.Rendering;

/// <summary>Represents a page to render, fetched direct under SCFD's user agent.</summary>
public sealed record RenderRequest
{
    /// <summary>Gets the page to render.</summary>
    public required Uri Url { get; init; }

    /// <summary>Gets the hard limit on the render.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
}
