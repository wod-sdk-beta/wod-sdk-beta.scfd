namespace ScfdAdapters.Tests.Integration;

// Shared PostgreSQL: an open write transaction holds back another test's cursor until the snapshot horizon advances.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PostSourceDeliveryCollection
{
    public const string Name = "Source delivery transactions";
}
