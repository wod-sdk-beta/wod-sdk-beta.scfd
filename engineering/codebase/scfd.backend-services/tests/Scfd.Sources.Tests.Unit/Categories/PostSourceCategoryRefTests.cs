using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins category refs and the source categories that resolve them: equality whatever the runtime type, the
/// wire form, and the refusal of a foreign source.</summary>
public sealed class PostSourceCategoryRefTests
{
    private const string Wire = """{"source":"olx_uz_website","layerType":"internal","key":"real-estate/apartments"}""";

    [Fact]
    public void Equality_ShouldReadSourceLayerAndKey_WhateverTheRuntimeType()
    {
        var typed = new ApartmentsRef();
        var plain = new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.Internal, "real-estate/apartments");

        typed.Equals(plain).Should().BeTrue();
        plain.Equals(typed).Should().BeTrue();
        (plain == typed).Should().BeTrue();
        typed.GetHashCode().Should().Be(plain.GetHashCode());
        plain.Should().NotBe(new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.External, "real-estate/apartments"));
        plain.Should().NotBe(new PostSourceCategoryRef("birbir", CategoryLayerType.Internal, "real-estate/apartments"));
        plain.ToString().Should().Be("olx_uz_website:internal:real-estate/apartments");
    }

    [Fact]
    public void Wire_ShouldBeSourceLayerAndKey_InLowercase()
    {
        JsonSerializer.Serialize<PostSourceCategoryRef>(new ApartmentsRef()).Should().Be(Wire);
        JsonSerializer.Deserialize<PostSourceCategoryRef>(Wire).Should().Be(new ApartmentsRef());
        JsonSerializer.Serialize(CategoryDealType.Daily).Should().Be("\"daily\"");
        JsonSerializer.Deserialize<CategoryDealType>("\"exchange\"").Should().Be(CategoryDealType.Exchange);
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

    [Fact]
    public void PostSourceCategoryLayers_ShouldResolveOwnRefs_AndRefuseAForeignSource()
    {
        var categories = new PostSourceCategoryLayers(CategoryFixture.Map());

        categories.HasMatch(new ApartmentsRef()).Should().BeTrue();
        categories.HasMatch(new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.External, "jobs")).Should().BeTrue();
        categories.HasMatch(new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.Internal, "jobs")).Should().BeFalse();
        categories.Resolve(new ApartmentsRef()).Should().BeOfType<InternalCategorySpec>()
            .Which.Merges.Should().Equal("real-estate/apartments");
        categories.Resolve(new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.External, "jobs/drivers"))
            .Should().BeOfType<ExternalCategorySpec>().Which.Route.Should().Be("/rabota/voditeli/");

        var unknown = () => categories.Resolve(new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.Internal, "jobs"));
        var foreign = () => categories.HasMatch(new PostSourceCategoryRef("birbir", CategoryLayerType.Internal, "real-estate"));

        categories.Source.Should().Be("olx_uz_website");
        unknown.Should().Throw<ArgumentException>().WithMessage("*internal tree of 'olx_uz_website' lacks*'jobs'*");
        foreign.Should().Throw<ArgumentException>().WithMessage("*'birbir'*not 'olx_uz_website'*");
    }

    private sealed class ApartmentsRef() : PostSourceCategoryRef("olx_uz_website", CategoryLayerType.Internal, "real-estate/apartments");
}
