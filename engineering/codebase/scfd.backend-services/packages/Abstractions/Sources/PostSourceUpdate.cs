namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Represents changes to a source's display name, publisher, pause state or model access.</summary>
public sealed record PostSourceUpdate
{
    /// <summary>Gets the display name to assign.</summary>
    public string? Name { get; init; }

    /// <summary>Gets the publisher to assign to the source.</summary>
    public Guid? PostPublisherId { get; init; }

    /// <summary>Gets the source's requested pause state.</summary>
    public bool? IsPaused { get; init; }

    /// <summary>Gets whether model processors may read the source's text.</summary>
    /// <remarks>This is the boolean alias for automatic or off.</remarks>
    public bool? IsAiAllowed { get; init; }

    /// <summary>Gets the requested model access mode.</summary>
    public ModelProcessingModeType? ModelProcessingModeType { get; init; }

    /// <summary>Resolves the requested model access from the mode and its boolean alias.</summary>
    /// <returns>The requested mode, if supplied, and whether the two settings disagree.</returns>
    public (ModelProcessingModeType? Mode, bool HasConflict) ResolveModelProcessing() => (ModelProcessingModeType, IsAiAllowed) switch
    {
        ({ } mode, { } allowed) => (mode, allowed != (mode != global::WoW.Two.Sdk.Beta.Be.Scfd.Sources.ModelProcessingModeType.Off)),
        ({ } mode, null) => (mode, false),
        (null, { } allowed) => (allowed ? global::WoW.Two.Sdk.Beta.Be.Scfd.Sources.ModelProcessingModeType.Auto : global::WoW.Two.Sdk.Beta.Be.Scfd.Sources.ModelProcessingModeType.Off, false),
        _ => (null, false),
    };
}
