using WoD.Sdk.Beta.Be.Data.Abstractions;

namespace Be.Data.Tests.Unit;

/// <summary>Represents a stored entity for the entity projection.</summary>
/// <param name="Id">The entity's identifier.</param>
public sealed record SampleEntity(Guid Id) : IEntityWithId<Guid>;
