using Microsoft.EntityFrameworkCore;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Configurations;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Configurations;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Configurations;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;

namespace WoD.Sdk.Beta.Be.Eca;

/// <summary>Maps the ECA aggregates onto a consumer's model.</summary>
public static class EcaModelBuilderExtensions
{
    /// <summary>Applies the content publisher and content source mappings, and the category root when asked.</summary>
    /// <param name="modelBuilder">The consumer's model builder.</param>
    /// <param name="mapCategories">Whether the model maps categories; a model with no category type passes false.</param>
    /// <returns>The same model builder, for chaining.</returns>
    public static ModelBuilder ApplyEcaConfigurations(this ModelBuilder modelBuilder, bool mapCategories = true)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfiguration(new ContentPublisherEntityConfiguration());
        modelBuilder.ApplyConfiguration(new ContentSourceEntityConfiguration());
        if (mapCategories)
            modelBuilder.ApplyConfiguration(new ContentSourceCategoryEntityConfiguration());
        else
            modelBuilder.Entity<ContentSourceEntity>().Ignore(row => row.Categories);
        return modelBuilder;
    }
}
