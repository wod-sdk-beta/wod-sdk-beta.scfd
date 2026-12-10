using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins the rules a reference to one category of a post source must meet.</summary>
public sealed class PostSourceCategoryRefModelValidatorTests
{
    private static readonly PostSourceCategoryRefModelValidator Validator = new();

    [Theory]
    [InlineData(PostSourceCategoryLayerType.External, "RealEstateApartments")]
    [InlineData(PostSourceCategoryLayerType.Internal, "Jobs")]
    public void Validate_ShouldPass_ARefOfAPostSourceKeyAndAKey(PostSourceCategoryLayerType layer, string key)
    {
        Validator.Validate(new PostSourceCategoryRefModel("olx_uz_website", layer, key)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" olx_uz_website")]
    [InlineData("olx-uz")]
    [InlineData("OLX")]
    public void Validate_ShouldFail_WhenTheSourceIsNotATrimmedSnakeCasePostSourceKey(string source)
    {
        var result = Validator.Validate(new PostSourceCategoryRefModel(source, PostSourceCategoryLayerType.External, "a"));

        result.Errors.Should().Contain(error => error.PropertyName == nameof(PostSourceCategoryRefModel.Source));
    }

    [Fact]
    public void Validate_ShouldFail_WhenTheSourceIsLongerThanAPostSourceKey()
    {
        var result = Validator.Validate(new PostSourceCategoryRefModel(new string('a', 129), PostSourceCategoryLayerType.External, "a"));

        result.Errors.Should().Contain(error => error.PropertyName == nameof(PostSourceCategoryRefModel.Source));
    }

    [Fact]
    public void Validate_ShouldFail_WhenTheLayerIsNotADefinedValue()
    {
        var result = Validator.Validate(new PostSourceCategoryRefModel("olx_uz_website", (PostSourceCategoryLayerType)99, "a"));

        result.Errors.Should().Contain(error => error.PropertyName == nameof(PostSourceCategoryRefModel.LayerType));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Validate_ShouldFail_WhenTheKeyIsEmpty(string key)
    {
        var result = Validator.Validate(new PostSourceCategoryRefModel("olx_uz_website", PostSourceCategoryLayerType.External, key));

        result.Errors.Should().Contain(error => error.PropertyName == nameof(PostSourceCategoryRefModel.Key));
    }

    [Fact]
    public void Validate_ShouldFail_WhenTheKeyIsLongerThan128Characters()
    {
        var long128 = Validator.Validate(new PostSourceCategoryRefModel("olx_uz_website", PostSourceCategoryLayerType.External, new string('A', 128)));
        var long129 = Validator.Validate(new PostSourceCategoryRefModel("olx_uz_website", PostSourceCategoryLayerType.External, new string('A', 129)));

        long128.IsValid.Should().BeTrue();
        long129.Errors.Should().Contain(error => error.PropertyName == nameof(PostSourceCategoryRefModel.Key));
    }

    [Fact]
    public void Validate_ShouldFail_ForANullRef()
    {
        Validator.Validate((PostSourceCategoryRefModel)null!).Errors.Should().ContainSingle().Which.ErrorMessage.Should().Contain("category reference");
    }
}
