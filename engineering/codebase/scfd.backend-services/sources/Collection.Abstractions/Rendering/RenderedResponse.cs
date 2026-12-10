namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Rendering;

/// <summary>Represents a JSON response fetched during page rendering.</summary>
public sealed record RenderedResponse
{
    /// <summary>Gets the URL the page fetched.</summary>
    public required Uri Url { get; init; }

    /// <summary>Gets the response's media type.</summary>
    public string? ContentType { get; init; }

    /// <summary>Gets the response body.</summary>
    public required string Body { get; init; }
}
