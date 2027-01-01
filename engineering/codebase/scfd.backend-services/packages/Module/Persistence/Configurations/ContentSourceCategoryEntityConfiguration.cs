using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;

/// <summary>Configures the content source category entity and its content source categories table.</summary>
/// <remarks>The store's foreign key pairs the source id with its key, the discriminator; the model maps the id.</remarks>
internal sealed class ContentSourceCategoryEntityConfiguration : IEntityTypeConfiguration<ContentSourceCategoryEntity>
{
    /// <summary>Holds the name of the content source categories table.</summary>
    public const string TableName = "content_source_categories";

    /// <summary>Holds the name of the foreign key to the content sources table.</summary>
    public const string ContentSourceConstraint = "fk_content_source_categories_content_source";

    /// <summary>Holds the name of the deferred unique constraint on a source's final routes.</summary>
    public const string RouteConstraint = "ux_content_source_categories_source_route";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ContentSourceCategoryEntity> builder)
    {
        builder
            .ToTable(TableName);

        builder
            .HasKey(row => row.Id);

        builder
            .Ignore(row => row.Key);

        builder
            .Property(row => row.ContentSourceKey)
            .HasMaxLength(ContentSourceKey.MaxLength)
            .HasConversion(key => key.Value, text => new ContentSourceKey(text));

        builder
            .HasDiscriminator(row => row.ContentSourceKey);

        builder
            .HasOne(row => row.ContentSource)
            .WithMany(source => source.Categories)
            .HasForeignKey(row => row.ContentSourceId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName(ContentSourceConstraint);
    }
}
