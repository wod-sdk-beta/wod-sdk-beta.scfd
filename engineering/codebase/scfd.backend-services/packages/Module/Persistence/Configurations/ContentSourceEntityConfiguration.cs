using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Configurations;

/// <summary>Configures the content source entity and its content sources table.</summary>
/// <remarks>The store's foreign key pairs the publisher id with its key; the model maps the id.</remarks>
internal sealed class ContentSourceEntityConfiguration : IEntityTypeConfiguration<ContentSourceEntity>
{
    /// <summary>Holds the name of the content sources table.</summary>
    public const string TableName = "content_sources";

    /// <summary>Holds the name of the unique constraint on the platform and the address.</summary>
    public const string AddressConstraint = "ux_content_sources_address";

    /// <summary>Holds the name of the foreign key to the content publishers table.</summary>
    public const string PublisherConstraint = "fk_content_sources_content_publisher";

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ContentSourceEntity> builder)
    {
        builder
            .ToTable(TableName);

        builder
            .HasKey(row => row.Id);

        builder
            .Property(row => row.Key)
            .HasMaxLength(ContentSourceKey.MaxLength)
            .HasConversion(key => key.Value, text => new ContentSourceKey(text));

        builder
            .Property(row => row.ContentPublisherKey)
            .HasMaxLength(OrganizationKey.MaxLength)
            .HasConversion(key => key.Value, text => new OrganizationKey(text));

        builder
            .Property(row => row.Name)
            .HasMaxLength(ContentSourceConstants.MaxNameLength);

        builder
            .Property(row => row.Url)
            .HasMaxLength(ContentSourceConstants.MaxUrlLength)
            .HasConversion(url => url.AbsoluteUri, text => new Uri(text, UriKind.Absolute));

        builder
            .HasOne(row => row.ContentPublisher)
            .WithMany(publisher => publisher.ContentSources)
            .HasForeignKey(row => row.ContentPublisherId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName(PublisherConstraint);
    }
}
