using System.Reflection;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Entities;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Entities;

namespace Eca.Tests.Architecture.Relationships;

/// <summary>Each link between two ECA entities has a foreign-key member and a navigation on both ends.</summary>
public sealed class EntityRelationshipTests
{
    public static TheoryData<Type, string, Type> Members => new()
    {
        { typeof(ContentSourceEntity), nameof(ContentSourceEntity.ContentPublisherId), typeof(Guid) },
        { typeof(ContentSourceEntity), nameof(ContentSourceEntity.ContentPublisher), typeof(ContentPublisherEntity) },
        { typeof(ContentSourceEntity), nameof(ContentSourceEntity.Categories), typeof(ICollection<ContentSourceCategoryEntity>) },
        { typeof(ContentPublisherEntity), nameof(ContentPublisherEntity.ContentSources), typeof(ICollection<ContentSourceEntity>) },
        { typeof(ContentSourceCategoryEntity), nameof(ContentSourceCategoryEntity.ContentSourceId), typeof(Guid) },
        { typeof(ContentSourceCategoryEntity), nameof(ContentSourceCategoryEntity.ContentSource), typeof(ContentSourceEntity) },
    };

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
    public void ContentSourceEntity_ShouldStartWithNoCategories_WhenCreated()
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
        Assert.Null(source.ContentPublisher);
    }
}
