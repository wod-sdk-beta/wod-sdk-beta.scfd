namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Rendering;

/// <summary>Represents a page render request.</summary>
public sealed record RenderRequest
{
    /// <summary>Gets the page to render.</summary>
    public required Uri Url { get; init; }

    /// <summary>Gets the hard limit on the render.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);
}
