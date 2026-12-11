using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace Eca.Tests.Unit.Categories;

/// <summary>Pins category refs: equality, the wire form and what the constructor checks.</summary>
public sealed class ContentSourceCategoryRefModelTests
{
    private const string Wire = """{"source":"olx_uz_website","layerType":"internal","key":"RealEstateApartments"}""";

    [Fact]
    public void Equality_ShouldReadSourceLayerAndKey()
    {
        var first = Apartments();
        var second = Apartments();

        first.Equals(second).Should().BeTrue();
        first.Equals((object)second).Should().BeTrue();
        (first == second).Should().BeTrue();
        (first != second).Should().BeFalse();
        first.GetHashCode().Should().Be(second.GetHashCode());
        first.Should().NotBe(new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), ContentSourceCategoryLayerType.External, "RealEstateApartments"));
        first.Should().NotBe(new ContentSourceCategoryRefModel(new ContentSourceKey("birbir"), ContentSourceCategoryLayerType.Internal, "RealEstateApartments"));
        first.Should().NotBe(new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), ContentSourceCategoryLayerType.Internal, "realestateapartments"));
        first.ToString().Should().Be("olx_uz_website:internal:RealEstateApartments");
    }

    [Fact]
    public void Wire_ShouldBeSourceLayerAndKey_InLowercase()
    {
        JsonSerializer.Serialize(Apartments()).Should().Be(Wire);
        JsonSerializer.Deserialize<ContentSourceCategoryRefModel>(Wire).Should().Be(Apartments());
    }

    [Fact]
    public void Constructor_ShouldRefuseAnUnsetSourceOrANullKey_AndLeaveTheDataToTheValidator()
    {
        var noSource = () => new ContentSourceCategoryRefModel(default, ContentSourceCategoryLayerType.External, "a");
        var noKey = () => new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), ContentSourceCategoryLayerType.External, null!);

        noSource.Should().Throw<ArgumentNullException>();
        noKey.Should().Throw<ArgumentNullException>();
        new ContentSourceCategoryRefModel(new ContentSourceKey("Not A Key"), ContentSourceCategoryLayerType.External, "Real Estate").Key.Should().Be("Real Estate");
    }

    private static ContentSourceCategoryRefModel Apartments()
    {
        return new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), ContentSourceCategoryLayerType.Internal, "RealEstateApartments");
    }
}
