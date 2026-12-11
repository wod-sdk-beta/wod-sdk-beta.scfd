using System.Reflection;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Testing.Architecture;

namespace Eca.Tests.Architecture.Naming;

/// <summary>Every <c>IEntity</c> in the ECA aggregates assembly ends with <c>Entity</c>, singular.</summary>
public sealed class EntityNamingTests : EntityNamingTestBase
{
    protected override IEnumerable<Assembly> Assemblies =>
    [
        typeof(ContentPublisherEntity).Assembly,
    ];
}
