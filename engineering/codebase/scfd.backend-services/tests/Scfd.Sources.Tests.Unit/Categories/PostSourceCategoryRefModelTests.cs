using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins category refs: equality, the wire form and what the constructor checks.</summary>
public sealed class PostSourceCategoryRefModelTests
{
    private const string Wire = """{"source":"olx_uz_website","layerType":"internal","key":"RealEstateApartments"}""";

    [Fact]
    public void Equality_ShouldReadSourceLayerAndKey_WhateverTheRuntimeType()
    {
        var typed = new ApartmentsRef();
        var plain = new PostSourceCategoryRefModel("olx_uz_website", PostSourceCategoryLayerType.Internal, "RealEstateApartments");

        typed.Equals(plain).Should().BeTrue();
        plain.Equals(typed).Should().BeTrue();
        (plain == typed).Should().BeTrue();
        typed.GetHashCode().Should().Be(plain.GetHashCode());
        plain.Should().NotBe(new PostSourceCategoryRefModel("olx_uz_website", PostSourceCategoryLayerType.External, "RealEstateApartments"));
        plain.Should().NotBe(new PostSourceCategoryRefModel("birbir", PostSourceCategoryLayerType.Internal, "RealEstateApartments"));
        plain.ToString().Should().Be("olx_uz_website:internal:RealEstateApartments");
    }

    [Fact]
    public void Wire_ShouldBeSourceLayerAndKey_InLowercase()
    {
        JsonSerializer.Serialize<PostSourceCategoryRefModel>(new ApartmentsRef()).Should().Be(Wire);
        JsonSerializer.Deserialize<PostSourceCategoryRefModel>(Wire).Should().Be(new ApartmentsRef());
    }

    [Fact]
    public void Constructor_ShouldRefuseANullSourceOrKey_AndLeaveTheDataToTheValidator()
    {
        var noSource = () => new PostSourceCategoryRefModel(null!, PostSourceCategoryLayerType.External, "a");
        var noKey = () => new PostSourceCategoryRefModel("olx_uz_website", PostSourceCategoryLayerType.External, null!);

        noSource.Should().Throw<ArgumentNullException>();
        noKey.Should().Throw<ArgumentNullException>();
        new PostSourceCategoryRefModel("Not A Key", PostSourceCategoryLayerType.External, "Real Estate").Key.Should().Be("Real Estate");
    }

    private sealed class ApartmentsRef() : PostSourceCategoryRefModel("olx_uz_website", PostSourceCategoryLayerType.Internal, "RealEstateApartments");
}
