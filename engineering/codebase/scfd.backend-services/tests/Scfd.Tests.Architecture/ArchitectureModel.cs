using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Architecture;

/// <summary>Builds the module model with a sample source and its categories, without opening a connection.</summary>
internal static class ArchitectureModel
{
    internal static ScfdDbContext CreateContext()
    {
        return new(
            new DbContextOptionsBuilder<ScfdDbContext>()
                .UseNpgsql("Host=127.0.0.1;Port=1;Database=unused;Timeout=1", ScfdEnumMappings.MapOnContext)
                .UseSnakeCaseNamingConvention()
                .Options,
            [new ContentSourceCategoryContribution<ShapeExternalType>(new ContentSourceKey("shape_source"))]);
    }

    /// <summary>Provides an external category for the sample source.</summary>
    private enum ShapeExternalType
    {
        Shapes = 1,
    }
}
