namespace WoW.Two.Sdk.Beta.Be.Scfd.Sources;

/// <summary>Refers to how a model may process a source's posts: never, by operator run or automatically.</summary>
/// <remarks>A post whose title or text comes from several sources takes the strictest of their modes.</remarks>
public enum ModelProcessingModeType
{
    /// <summary>Nothing from the source is ever sent to a model: no queue, no operator run, no eval item.</summary>
    Off,

    /// <summary>Nothing queues on its own; an operator run, an eval item or a manual stage may use a model.</summary>
    Manual,

    /// <summary>Post writes queue model processing and scheduled stages may use a model.</summary>
    Auto,
}
