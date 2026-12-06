namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Names one registered pipeline and its handler type.</summary>
internal sealed record SourceCollectionPipelineRegistration(string Name, Type Handler);
