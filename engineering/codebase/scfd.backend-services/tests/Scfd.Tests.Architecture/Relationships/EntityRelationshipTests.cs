using System.Reflection;
using WoD.Sdk.Beta.Be.Scfd.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Repositories;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Entities;
using WoD.Sdk.Beta.Be.Scfd.Sources;

namespace Scfd.Tests.Architecture.Relationships;

/// <summary>SCFD content relationships expose a foreign key and both navigations.</summary>
public sealed class EntityRelationshipTests
{
    public static TheoryData<Type, string, Type> Members => new()
    {
        { typeof(ContentSourceEntity), nameof(ContentSourceEntity.ContentPublisherId), typeof(Guid) },
        { typeof(ContentSourceEntity), nameof(ContentSourceEntity.ContentPublisher), typeof(ContentPublisherEntity) },
        { typeof(ContentSourceEntity), nameof(ContentSourceEntity.Settings), typeof(ContentSourceSettingsEntity) },
        { typeof(ContentSourceSettingsEntity), nameof(ContentSourceSettingsEntity.ContentSourceId), typeof(Guid) },
        { typeof(ContentSourceSettingsEntity), nameof(ContentSourceSettingsEntity.ContentSource), typeof(ContentSourceEntity) },
        { typeof(ContentSourceEntity), nameof(ContentSourceEntity.Categories), typeof(ICollection<ContentSourceCategoryEntity>) },
        { typeof(ContentPublisherEntity), nameof(ContentPublisherEntity.ContentSources), typeof(ICollection<ContentSourceEntity>) },
        { typeof(ContentSourceCategoryEntity), nameof(ContentSourceCategoryEntity.ContentSourceId), typeof(Guid) },
        { typeof(ContentSourceCategoryEntity), nameof(ContentSourceCategoryEntity.ContentSource), typeof(ContentSourceEntity) },
    };

    [Fact]
    public void StoredContent_ShouldStayInternalInSourceCollectionAggregates()
    {
        Type[] entities =
        [
            typeof(ContentPublisherEntity), typeof(ContentSourceEntity), typeof(ContentSourceSettingsEntity),
            typeof(ContentSourceCategoryEntity), typeof(ContentSourceCategoryEntity<>),
        ];

        var aggregates = typeof(IContentPublisherRepository).Assembly;
        Assert.Equal("WoD.Sdk.Beta.Be.Scfd.SourceCollection.Aggregates", aggregates.GetName().Name);
        Assert.NotSame(typeof(ScfdDbContext).Assembly, aggregates);
        foreach (var entity in entities)
        {
            Assert.Same(aggregates, entity.Assembly);
            Assert.True(entity.IsNotPublic, entity.FullName);
        }
    }

    [Fact]
    public void SourceContracts_ShouldBeIndependentOfTheStore()
    {
        var contracts = typeof(ContentPublisherModel).Assembly;
        Assert.Equal("WoD.Sdk.Beta.Be.Scfd.SourceCollection.Abstractions", contracts.GetName().Name);
        Assert.Same(contracts, typeof(ContentSourceModel).Assembly);
        Assert.Same(contracts, typeof(CapabilityPolicy).Assembly);
        Assert.DoesNotContain(contracts.GetReferencedAssemblies(), reference =>
            reference.Name is "WoD.Sdk.Beta.Be.Scfd.Module" or "WoD.Sdk.Beta.Be.Scfd.Abstractions"
                or "WoD.Sdk.Beta.Be.Scfd.SourceCollection.Aggregates" or "Microsoft.EntityFrameworkCore");
    }

    [Theory]
    [MemberData(nameof(Members))]
    public void Entity_ShouldDeclareTheRelationshipMember_WhenItLinksAnotherEntity(Type entity, string member, Type type)
    {
        var property = entity.GetProperty(member, BindingFlags.Public | BindingFlags.Instance);

        Assert.NotNull(property);
        Assert.Equal(type, property.PropertyType);
        Assert.True(property.CanRead && property.CanWrite, $"{entity.Name}.{member} is a plain property.");
    }

    [Fact]
    public void ContentSourceEntity_ShouldStartWithUnloadedRelationships_WhenCreated()
    {
        var source = new ContentSourceEntity
        {
            Id = Guid.NewGuid(),
            Key = new("olx_uz_website"),
            ContentPublisherId = Guid.NewGuid(),
            ContentPublisherKey = new("olx_uz"),
            Name = "OLX",
            PlatformInstanceType = default,
            Url = new Uri("https://www.olx.uz/"),
            ReadMethod = default,
            IsRegistered = true,
        };

        Assert.Empty(source.Categories);
        Assert.Null(source.Settings);
        Assert.Null(source.ContentPublisher);
    }
}
