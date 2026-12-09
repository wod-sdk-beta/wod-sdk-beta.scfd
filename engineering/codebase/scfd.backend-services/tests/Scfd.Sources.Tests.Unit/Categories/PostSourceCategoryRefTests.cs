using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins category refs: equality whatever the runtime type, the wire form and what the constructor checks.</summary>
public sealed class PostSourceCategoryRefTests
{
    private const string Wire = """{"source":"olx_uz_website","layerType":"internal","key":"RealEstateApartments"}""";

    [Fact]
    public void Equality_ShouldReadSourceLayerAndKey_WhateverTheRuntimeType()
    {
        var typed = new ApartmentsRef();
        var plain = new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.Internal, "RealEstateApartments");

        typed.Equals(plain).Should().BeTrue();
        plain.Equals(typed).Should().BeTrue();
        (plain == typed).Should().BeTrue();
        typed.GetHashCode().Should().Be(plain.GetHashCode());
        plain.Should().NotBe(new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.External, "RealEstateApartments"));
        plain.Should().NotBe(new PostSourceCategoryRef("birbir", CategoryLayerType.Internal, "RealEstateApartments"));
        plain.ToString().Should().Be("olx_uz_website:internal:RealEstateApartments");
    }

    [Fact]
    public void Wire_ShouldBeSourceLayerAndKey_InLowercase()
    {
        JsonSerializer.Serialize<PostSourceCategoryRef>(new ApartmentsRef()).Should().Be(Wire);
        JsonSerializer.Deserialize<PostSourceCategoryRef>(Wire).Should().Be(new ApartmentsRef());
    }

    [Fact]
    public void Constructor_ShouldRefuseANullSourceOrKey_AndLeaveTheDataToTheValidator()
    {
        var noSource = () => new PostSourceCategoryRef(null!, CategoryLayerType.External, "a");
        var noKey = () => new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.External, null!);

        noSource.Should().Throw<ArgumentNullException>();
        noKey.Should().Throw<ArgumentNullException>();
        new PostSourceCategoryRef("Not A Key", CategoryLayerType.External, "Real Estate").Key.Should().Be("Real Estate");
    }

    private sealed class ApartmentsRef() : PostSourceCategoryRef("olx_uz_website", CategoryLayerType.Internal, "RealEstateApartments");
}
