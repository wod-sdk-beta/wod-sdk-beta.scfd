using System.Text.Json;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents a source's public display metadata.</summary>
public sealed record ContentSourceConfigurationModel
{
    /// <summary>Gets the human-readable adapter name.</summary>
    public required string DisplayName { get; init; }
    /// <summary>Gets whether local configuration is sufficient to attempt execution.</summary>
    public ContentSourceReadinessType ReadinessType { get; init; } = ContentSourceReadinessType.Ready;
    /// <summary>Gets an operator-facing configuration message without secret values.</summary>
    public string? Message { get; init; }
    /// <summary>Gets a declarative JSON Schema for the saved pipeline scope. Execution remains authoritative.</summary>
    public required JsonElement ScopeSchema { get; init; }
    /// <summary>Gets the JSON Schema of the adapter's native <c>sourceFields</c> envelope, if declared.</summary>
    public JsonElement? SourceFieldsSchema { get; init; }
    /// <summary>Gets the optional facets this adapter supports over its stored posts.</summary>
    public IReadOnlyList<ContentSourcePostFilterDefinition> PostFilters { get; init; } = [];
    /// <summary>Gets the optional capture-evidence sections this source displays in the console.</summary>
    public ContentSourcePostView PostView { get; init; } = new();
}

/// <summary>Represents a source's captured-post evidence configuration.</summary>
public sealed record ContentSourcePostView
{
    /// <summary>Gets whether captured photos appear in the photo gallery.</summary>
    public bool ShouldShowPhotos { get; init; } = true;
    /// <summary>Gets whether the captured source text appears below the capture record.</summary>
    public bool ShouldShowSourceText { get; init; }
}
