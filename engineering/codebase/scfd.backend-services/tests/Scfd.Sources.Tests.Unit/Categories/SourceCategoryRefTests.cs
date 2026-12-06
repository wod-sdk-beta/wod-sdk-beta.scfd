using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Categories;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins category refs and the source categories that resolve them: equality whatever the runtime type, the
/// wire form, and the refusal of a foreign source.</summary>
public sealed class SourceCategoryRefTests
{
    private const string Wire = """{"source":"olx-uz","layer":"internal","key":"real-estate/apartments"}""";

    [Fact]
    public void Equality_ShouldReadSourceLayerAndKey_WhateverTheRuntimeType()
    {
        var typed = new ApartmentsRef();
        var plain = new SourceCategoryRef("olx-uz", CategoryLayer.Internal, "real-estate/apartments");

        typed.Equals(plain).Should().BeTrue();
        plain.Equals(typed).Should().BeTrue();
        (plain == typed).Should().BeTrue();
        typed.GetHashCode().Should().Be(plain.GetHashCode());
        plain.Should().NotBe(new SourceCategoryRef("olx-uz", CategoryLayer.External, "real-estate/apartments"));
        plain.Should().NotBe(new SourceCategoryRef("birbir", CategoryLayer.Internal, "real-estate/apartments"));
        plain.ToString().Should().Be("olx-uz:internal:real-estate/apartments");
    }

    [Fact]
    public void Wire_ShouldBeSourceLayerAndKey_InLowercase()
    {
        JsonSerializer.Serialize<SourceCategoryRef>(new ApartmentsRef()).Should().Be(Wire);
        JsonSerializer.Deserialize<SourceCategoryRef>(Wire).Should().Be(new ApartmentsRef());
        JsonSerializer.Serialize(SourceDeal.Daily).Should().Be("\"daily\"");
        JsonSerializer.Deserialize<SourceDeal>("\"exchange\"").Should().Be(SourceDeal.Exchange);
    }

    [Theory]
    [InlineData("", "a")]
    [InlineData("olx-uz", "Real Estate")]
    [InlineData("olx-uz", "")]
    public void Constructor_ShouldRefuseABlankSourceOrAMalformedKey(string source, string key)
    {
        var create = () => new SourceCategoryRef(source, CategoryLayer.External, key);

        create.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SourceCategories_ShouldResolveOwnRefs_AndRefuseAForeignSource()
    {
        var categories = new SourceCategories(CategoryFixture.Source, CategoryFixture.Map());

        categories.HasMatch(new ApartmentsRef()).Should().BeTrue();
        categories.HasMatch(new SourceCategoryRef("olx-uz", CategoryLayer.External, "jobs")).Should().BeTrue();
        categories.HasMatch(new SourceCategoryRef("olx-uz", CategoryLayer.Internal, "jobs")).Should().BeFalse();
        categories.Resolve(new ApartmentsRef()).Should().BeOfType<InternalCategoryNode>()
            .Which.Merges.Should().Equal("real-estate/apartments");
        categories.Resolve(new SourceCategoryRef("olx-uz", CategoryLayer.External, "jobs/drivers"))
            .Should().BeOfType<SourceCategoryNode>().Which.Route.Should().Be("/rabota/voditeli/");

        var unknown = () => categories.Resolve(new SourceCategoryRef("olx-uz", CategoryLayer.Internal, "jobs"));
        var foreign = () => categories.HasMatch(new SourceCategoryRef("birbir", CategoryLayer.Internal, "real-estate"));

        unknown.Should().Throw<ArgumentException>().WithMessage("*internal tree of 'olx-uz' lacks*'jobs'*");
        foreign.Should().Throw<ArgumentException>().WithMessage("*'birbir'*not 'olx-uz'*");
    }

    private sealed class ApartmentsRef() : SourceCategoryRef("olx-uz", CategoryLayer.Internal, "real-estate/apartments");
}
