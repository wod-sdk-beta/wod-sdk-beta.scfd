using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;

/// <summary>Configures the post source entity and its post sources table of settings.</summary>
/// <remarks>Every read includes the content source, so a settings row always carries its identity.</remarks>
internal sealed class PostSourceEntityConfiguration : IEntityTypeConfiguration<PostSourceEntity>
{
    /// <summary>Holds the name of the post sources table.</summary>
    public const string TableName = "post_sources";

    /// <summary>Holds the name of the foreign key from a settings row to its content source.</summary>
    public const string ContentSourceConstraint = "fk_post_sources_content_source";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<PostSourceEntity> builder)
    {
        builder
            .ToTable(TableName);

        builder
            .HasKey(row => row.Id);

        builder
            .Property(row => row.ModelProcessingModeType)
            .HasConversion(ScfdValueConverters.Text<ModelProcessingModeType>());

        builder
            .Property(row => row.CapabilityPolicy)
            .HasColumnType("jsonb");

        builder
            .HasOne(row => row.ContentSource)
            .WithOne()
            .HasForeignKey<PostSourceEntity>(row => row.Id)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName(ContentSourceConstraint);

        builder
            .Navigation(row => row.ContentSource)
            .AutoInclude();
    }
}
