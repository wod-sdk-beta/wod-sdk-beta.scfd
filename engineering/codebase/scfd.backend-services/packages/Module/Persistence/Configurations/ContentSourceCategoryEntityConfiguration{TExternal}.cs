using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;

/// <summary>Maps a source's <see cref="ContentSourceCategoryEntity{TExternal}"/> onto the shared table.</summary>
/// <typeparam name="TExternal">The source's external enum.</typeparam>
/// <param name="source">The key of the source, which is the discriminator value of its rows.</param>
internal sealed class ContentSourceCategoryEntityConfiguration<TExternal>(ContentSourceKey source)
    : IEntityTypeConfiguration<ContentSourceCategoryEntity<TExternal>>
    where TExternal : struct, Enum
{
    /// <summary>Holds the column that keeps <c>External</c>.</summary>
    public const string ExternalColumn = "external_key";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ContentSourceCategoryEntity<TExternal>> builder)
    {
        builder.HasBaseType<ContentSourceCategoryEntity>();
        builder.HasDiscriminator().HasValue(source);
        builder.Property(row => row.External).HasColumnName(ExternalColumn).IsRequired().HasConversion(ScfdValueConverters.Text<TExternal>());
    }
}
