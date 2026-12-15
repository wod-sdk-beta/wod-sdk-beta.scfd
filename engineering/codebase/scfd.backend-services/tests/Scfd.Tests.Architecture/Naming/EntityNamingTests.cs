using System.Reflection;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Testing.Architecture;

namespace Scfd.Tests.Architecture.Naming;

/// <summary>Every <c>IEntity</c> type the SCFD engine assemblies hold ends with <c>Entity</c>, singular.</summary>
public sealed class EntityNamingTests : EntityNamingTestBase
{
    protected override IEnumerable<Assembly> Assemblies =>
    [
        typeof(ScfdDbContext).Assembly,
        typeof(ContentPublisherEntity).Assembly,
    ];
}
