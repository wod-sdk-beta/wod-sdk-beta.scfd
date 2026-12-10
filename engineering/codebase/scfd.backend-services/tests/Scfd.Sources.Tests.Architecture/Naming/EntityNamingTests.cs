using System.Reflection;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Entities;
using WoW.Two.Sdk.Beta.Be.Testing.Architecture;

namespace Scfd.Sources.Tests.Architecture.Naming;

/// <summary>Every <c>IEntity</c> in the Sources aggregates assembly ends with <c>Entity</c>, singular.</summary>
public sealed class EntityNamingTests : EntityNamingTestBase
{
    protected override IEnumerable<Assembly> Assemblies =>
    [
        typeof(PostPublisherEntity).Assembly,
    ];
}
