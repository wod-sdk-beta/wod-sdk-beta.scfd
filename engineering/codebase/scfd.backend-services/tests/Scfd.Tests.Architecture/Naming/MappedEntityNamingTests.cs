using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Testing.Data.Architecture;

namespace Scfd.Tests.Architecture.Naming;

/// <summary>Every non-owned entity <see cref="ScfdDbContext"/> maps ends with <c>Entity</c>, singular.</summary>
public sealed class MappedEntityNamingTests : MappedEntityNamingTestBase
{
    protected override DbContext CreateContext()
    {
        return ArchitectureModel.CreateContext();
    }
}
