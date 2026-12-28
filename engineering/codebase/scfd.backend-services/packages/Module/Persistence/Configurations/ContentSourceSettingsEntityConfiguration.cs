using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Constants;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;

/// <summary>Maps a source's settings to its own row in the SCFD store.</summary>
/// <remarks>Every read includes the content source, so a settings row always carries its identity.</remarks>
internal sealed class ContentSourceSettingsEntityConfiguration : IEntityTypeConfiguration<ContentSourceSettingsEntity>
{
    /// <summary>Holds the name of the content source settings table.</summary>
    public const string TableName = "content_source_settings";

    /// <summary>Holds the name of the foreign key from a settings row to its content source.</summary>
    public const string ContentSourceConstraint = "fk_content_source_settings_content_source";

    /// <summary>Holds the name of the unique index that keeps one settings row per content source.</summary>
    public const string ContentSourceIndex = "ux_content_source_settings_content_source";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ContentSourceSettingsEntity> builder)
    {
        builder
            .ToTable(TableName);

        builder
            .HasKey(row => row.Id);

        builder
            .HasIndex(row => row.ContentSourceId)
            .IsUnique()
            .HasDatabaseName(ContentSourceIndex);

        builder
            .Property(row => row.ModelProcessingModeType)
            .HasConversion(ScfdValueConverters.Text<ModelProcessingModeType>());

        builder
            .Property(row => row.CapabilityPolicy)
            .HasColumnType("jsonb");

        builder
            .Property(row => row.CatalogKey)
            .HasMaxLength(ContentSourceSettingsConstants.MaxCatalogKeyLength);

        builder
            .HasOne(row => row.ContentSource)
            .WithOne(source => source.Settings)
            .HasForeignKey<ContentSourceSettingsEntity>(row => row.ContentSourceId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName(ContentSourceConstraint);

        builder
            .Navigation(row => row.ContentSource)
            .AutoInclude();
    }
}
