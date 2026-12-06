using System.Reflection;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Entities;
using WoW.Two.Sdk.Beta.Be.Testing.Architecture;

namespace Scfd.Tests.Architecture.Naming;

/// <summary>
/// Every <c>IEntity</c> type the SCFD assemblies hold ends with <c>Entity</c>, singular (entity convention § Type name).
/// Add an assembly here when a new project starts holding entities.
/// </summary>
public sealed class EntityNamingTests : EntityNamingTestBase
{
    protected override IEnumerable<Assembly> Assemblies =>
    [
        typeof(ScfdDbContext).Assembly,
        typeof(PostPublisherEntity).Assembly,
    ];
}
