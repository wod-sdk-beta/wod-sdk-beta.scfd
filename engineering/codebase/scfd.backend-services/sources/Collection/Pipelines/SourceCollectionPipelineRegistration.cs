namespace WoW.Two.Sdk.Beta.Be.Scfd.Collection.Pipelines;

/// <summary>Represents one registered pipeline and its handler type.</summary>
internal sealed record SourceCollectionPipelineRegistration(string Name, Type Handler);
