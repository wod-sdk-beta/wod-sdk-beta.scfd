using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Testing.Data.Architecture;

namespace Scfd.Tests.Architecture.Naming;

/// <summary>Every non-owned entity <see cref="ScfdDbContext"/> maps ends with <c>Entity</c>, singular.</summary>
public sealed class MappedEntityNamingTests : MappedEntityNamingTestBase
{
    protected override DbContext CreateContext() =>
        new ScfdDbContext(
            new DbContextOptionsBuilder<ScfdDbContext>()
                .UseNpgsql("Host=127.0.0.1;Port=1;Database=unused;Timeout=1", ScfdEnumMappings.MapOnContext)
                .UseSnakeCaseNamingConvention()
                .Options,
            [new ContentSourceCategoryContribution<ShapeExternalType>(new ContentSourceKey("shape_source"))]);

    /// <summary>Stands for a source's external enum: the model needs one source to map the category entity.</summary>
    public enum ShapeExternalType
    {
        Shapes = 1,
    }
}
