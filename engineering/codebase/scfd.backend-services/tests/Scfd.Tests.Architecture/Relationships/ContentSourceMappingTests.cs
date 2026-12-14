using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;

namespace Scfd.Tests.Architecture.Relationships;

/// <summary>Checks the module's pipeline and settings foreign keys against the source identity.</summary>
public sealed class ContentSourceMappingTests
{
    [Fact]
    public void Pipeline_ShouldReferenceTheStoredContentSourceById()
    {
        using var context = ArchitectureModel.CreateContext();
        var model = context.GetService<IDesignTimeModel>().Model;
        var pipeline = model.FindEntityType(typeof(PipelineEntity))!;
        var foreignKey = Assert.Single(pipeline.GetForeignKeys(), key =>
            key.Properties.Any(property => property.Name == nameof(PipelineEntity.ContentSourceId)));

        Assert.Equal(nameof(PipelineEntity.ContentSourceId), Assert.Single(foreignKey.Properties).Name);
        Assert.Equal(typeof(ContentSourceEntity), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(nameof(ContentSourceEntity.Id), Assert.Single(foreignKey.PrincipalKey.Properties).Name);
        Assert.True(foreignKey.IsRequired);
        Assert.False(foreignKey.IsUnique);
        Assert.Equal("fk_pipelines_content_source", foreignKey.GetConstraintName());
    }

    [Fact]
    public void Settings_ShouldRequireOneSourceAndOnlyAutoIncludeTheSource()
    {
        using var context = ArchitectureModel.CreateContext();
        var model = context.GetService<IDesignTimeModel>().Model;
        var settings = model.FindEntityType(typeof(ContentSourceSettingsEntity))!;
        var foreignKey = Assert.Single(settings.GetForeignKeys());

        Assert.Equal(nameof(ContentSourceSettingsEntity.ContentSourceId), Assert.Single(foreignKey.Properties).Name);
        Assert.Equal(typeof(ContentSourceEntity), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(nameof(ContentSourceEntity.Id), Assert.Single(foreignKey.PrincipalKey.Properties).Name);
        Assert.True(foreignKey.IsRequired);
        Assert.True(foreignKey.IsUnique);
        Assert.False(foreignKey.IsRequiredDependent);
        Assert.Equal("fk_content_source_settings_content_source", foreignKey.GetConstraintName());
        Assert.Equal(nameof(ContentSourceSettingsEntity.ContentSource), foreignKey.DependentToPrincipal!.Name);
        Assert.True(foreignKey.DependentToPrincipal.IsEagerLoaded);
        Assert.Equal(nameof(ContentSourceEntity.Settings), foreignKey.PrincipalToDependent!.Name);
        Assert.False(foreignKey.PrincipalToDependent.IsEagerLoaded);
    }
}
