using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins the rules a reference to one category of a post source's tree must meet.</summary>
public sealed class PostSourceCategoryRefValidatorTests
{
    private static readonly PostSourceCategoryRefValidator Validator = new();

    [Theory]
    [InlineData(CategoryLayerType.External, "real-estate/apartments")]
    [InlineData(CategoryLayerType.Internal, "jobs")]
    public void Validate_ShouldPass_ARefOfAPostSourceKeyAndAKey(CategoryLayerType layer, string key)
    {
        Validator.Validate(new PostSourceCategoryRef("olx_uz_website", layer, key)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" olx_uz_website")]
    [InlineData("olx-uz")]
    [InlineData("OLX")]
    public void Validate_ShouldFail_WhenTheSourceIsNotATrimmedSnakeCasePostSourceKey(string source)
    {
        var result = Validator.Validate(new PostSourceCategoryRef(source, CategoryLayerType.External, "a"));

        result.Errors.Should().Contain(error => error.PropertyName == nameof(PostSourceCategoryRef.Source));
    }

    [Fact]
    public void Validate_ShouldFail_WhenTheSourceIsLongerThanAPostSourceKey()
    {
        var result = Validator.Validate(new PostSourceCategoryRef(new string('a', 129), CategoryLayerType.External, "a"));

        result.Errors.Should().Contain(error => error.PropertyName == nameof(PostSourceCategoryRef.Source));
    }

    [Fact]
    public void Validate_ShouldFail_WhenTheLayerIsNotADefinedValue()
    {
        var result = Validator.Validate(new PostSourceCategoryRef("olx_uz_website", (CategoryLayerType)99, "a"));

        result.Errors.Should().Contain(error => error.PropertyName == nameof(PostSourceCategoryRef.LayerType));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Real Estate")]
    [InlineData("a//b")]
    [InlineData("a/")]
    [InlineData("A")]
    public void Validate_ShouldFail_WhenTheKeyIsNotACategoryKey(string key)
    {
        var result = Validator.Validate(new PostSourceCategoryRef("olx_uz_website", CategoryLayerType.External, key));

        result.Errors.Should().Contain(error => error.PropertyName == nameof(PostSourceCategoryRef.Key));
    }

    [Fact]
    public void Validate_ShouldFail_ForANullRef()
    {
        Validator.Validate((PostSourceCategoryRef)null!).Errors.Should().ContainSingle().Which.ErrorMessage.Should().Contain("category reference");
    }
}
