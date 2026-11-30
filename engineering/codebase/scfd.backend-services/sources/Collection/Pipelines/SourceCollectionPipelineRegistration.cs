namespace WoW.Two.Sdk.Beta.Be.Sources.Pipelines;

/// <summary>Names one registered pipeline and its handler type.</summary>
internal sealed record SourceCollectionPipelineRegistration(string Name, Type Handler);
