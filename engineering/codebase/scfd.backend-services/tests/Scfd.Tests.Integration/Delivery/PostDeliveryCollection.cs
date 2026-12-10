namespace Scfd.Tests.Integration.Delivery;

/// <summary>Isolates the deliberately held transaction; the snapshot horizon spans the cluster.</summary>
[CollectionDefinition("Post delivery transactions", DisableParallelization = true)]
public sealed class PostDeliveryCollection;
