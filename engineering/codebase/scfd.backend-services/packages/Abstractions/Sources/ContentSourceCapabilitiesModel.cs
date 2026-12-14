using WoD.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoD.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents the capabilities of a source's installed adapter.</summary>
public sealed record ContentSourceCapabilitiesModel
{
    /// <summary>Gets the source whose capabilities were resolved.</summary>
    public required Guid ContentSourceId { get; init; }
    /// <summary>Gets the selected adapter key, or null when none serves the source.</summary>
    public string? AdapterKey { get; init; }
    /// <summary>Gets whether the runtime enforces section paths on collection targets.</summary>
    public bool CanScopeByPath => true;
    /// <summary>Gets the work kinds declared by the selected adapter.</summary>
    public required IReadOnlyList<WorkType> WorkTypes { get; init; }
    /// <summary>Gets the adapter's safe configuration metadata.</summary>
    public required ContentSourceConfigurationModel Configuration { get; init; }
}
