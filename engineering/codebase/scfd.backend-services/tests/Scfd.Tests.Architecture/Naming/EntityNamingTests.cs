using System.Reflection;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Testing.Architecture;

namespace Scfd.Tests.Architecture.Naming;

/// <summary>Every <c>IEntity</c> type the SCFD engine assemblies hold ends with <c>Entity</c>, singular.</summary>
public sealed class EntityNamingTests : EntityNamingTestBase
{
    protected override IEnumerable<Assembly> Assemblies =>
    [
        typeof(ScfdDbContext).Assembly,
    ];
}
