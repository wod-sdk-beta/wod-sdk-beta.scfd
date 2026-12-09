using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;

namespace WoW.Two.Sdk.Beta.Be.Scfd.Steps;

/// <summary>Represents an adapter's source configuration and work plans.</summary>
public sealed record AdapterDescriptor
{
    /// <summary>Gets the source's canonical URL.</summary>
    public string? SourceUrl { get; init; }

    /// <summary>Gets the shared host key for pacing and health.</summary>
    public string? HostKey { get; init; }

    /// <summary>Gets the source's additional image hosts.</summary>
    public PostSourceMediaHosts? Media { get; init; }

    /// <summary>Gets the steps the adapter offers.</summary>
    public required IReadOnlyList<StepDescriptor> Steps { get; init; }

    /// <summary>Gets each work kind's plan: the step keys it runs, in order, such as capture →
    /// <c>enumerate, detail, contact, media, extract</c>.</summary>
    public required IReadOnlyDictionary<WorkType, IReadOnlyList<string>> Plans { get; init; }
}
