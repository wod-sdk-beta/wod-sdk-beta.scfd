namespace WoD.Sdk.Beta.Be.Scfd.Pipelines;

/// <summary>Represents what a pipeline target selects, in the source's own terms.</summary>
public sealed record PipelineTargetSelection
{
    /// <summary>Gets the snake_case name of the member in the source's external category enum.</summary>
    public string? ExternalCategoryKey { get; init; }

    /// <summary>Gets the region as the source's URLs name it, such as <c>tashkent</c>.</summary>
    public string? Region { get; init; }

    /// <summary>Gets the site section as the source's URLs name it, such as <c>exhibitions</c>.</summary>
    public string? Section { get; init; }

    /// <summary>Gets the language edition as the source's URLs name it, such as <c>ru</c>.</summary>
    public string? Locale { get; init; }
}
