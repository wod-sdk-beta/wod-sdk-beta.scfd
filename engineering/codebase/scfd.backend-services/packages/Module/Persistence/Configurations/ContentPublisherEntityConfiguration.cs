using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;

/// <summary>Configures the content publisher entity and its content publishers table.</summary>
internal sealed class ContentPublisherEntityConfiguration : IEntityTypeConfiguration<ContentPublisherEntity>
{
    /// <summary>Holds the name of the content publishers table.</summary>
    public const string TableName = "content_publishers";

    /// <summary>Holds the name of the unique index on the publisher's name in lower case.</summary>
    public const string NameIndex = "ux_content_publishers_name";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ContentPublisherEntity> builder)
    {
        builder
            .ToTable(TableName);

        builder
            .HasKey(row => row.Id);

        builder
            .Property(row => row.Key)
            .HasMaxLength(OrganizationKey.MaxLength)
            .HasConversion(key => key.Value, text => new OrganizationKey(text));

        builder
            .Property(row => row.Name)
            .HasMaxLength(ContentPublisherConstants.MaxNameLength);

        builder
            .Property(row => row.Description)
            .HasMaxLength(ContentPublisherConstants.MaxDescriptionLength);
    }
}
