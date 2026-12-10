using Microsoft.EntityFrameworkCore;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoW.Two.Sdk.Beta.Be.Testing.Data.Architecture;

namespace Scfd.Tests.Architecture.Naming;

/// <summary>Every non-owned entity <see cref="ScfdDbContext"/> maps ends with <c>Entity</c>, singular.</summary>
public sealed class MappedEntityNamingTests : MappedEntityNamingTestBase
{
    protected override DbContext CreateContext() =>
        new ScfdDbContext(
            new DbContextOptionsBuilder<ScfdDbContext>()
                .UseNpgsql("Host=127.0.0.1;Port=1;Database=unused;Timeout=1", ScfdEnumMappings.MapOnContext)
                .UseSnakeCaseNamingConvention()
                .Options);
}
