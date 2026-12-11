using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Validators;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;

namespace Eca.Tests.Unit.Categories;

/// <summary>Pins the rules a reference to one category of a content source must meet.</summary>
public sealed class ContentSourceCategoryRefModelValidatorTests
{
    private static readonly ContentSourceCategoryRefModelValidator Validator = new();

    [Theory]
    [InlineData(ContentSourceCategoryLayerType.External, "RealEstateApartments")]
    [InlineData(ContentSourceCategoryLayerType.Internal, "Jobs")]
    public void Validate_ShouldPass_ARefOfAContentSourceKeyAndAKey(ContentSourceCategoryLayerType layer, string key)
    {
        Validator.Validate(new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), layer, key)).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" olx_uz_website")]
    [InlineData("olx-uz")]
    [InlineData("OLX")]
    public void Validate_ShouldFail_WhenTheSourceIsNotATrimmedSnakeCaseContentSourceKey(string source)
    {
        var result = Validator.Validate(new ContentSourceCategoryRefModel(new ContentSourceKey(source), ContentSourceCategoryLayerType.External, "a"));

        result.Errors.Should().Contain(error => error.PropertyName == nameof(ContentSourceCategoryRefModel.Source));
    }

    [Fact]
    public void Validate_ShouldFail_WhenTheSourceIsLongerThanAContentSourceKey()
    {
        var atTheLimit = Validator.Validate(new ContentSourceCategoryRefModel(new ContentSourceKey(new string('a', ContentSourceKey.MaxLength)), ContentSourceCategoryLayerType.External, "a"));
        var overTheLimit = Validator.Validate(new ContentSourceCategoryRefModel(new ContentSourceKey(new string('a', ContentSourceKey.MaxLength + 1)), ContentSourceCategoryLayerType.External, "a"));

        atTheLimit.IsValid.Should().BeTrue();
        overTheLimit.Errors.Should().Contain(error => error.PropertyName == nameof(ContentSourceCategoryRefModel.Source));
    }

    [Fact]
    public void Validate_ShouldFail_WhenTheLayerIsNotADefinedValue()
    {
        var result = Validator.Validate(new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), (ContentSourceCategoryLayerType)99, "a"));

        result.Errors.Should().Contain(error => error.PropertyName == nameof(ContentSourceCategoryRefModel.LayerType));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Validate_ShouldFail_WhenTheKeyIsEmpty(string key)
    {
        var result = Validator.Validate(new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), ContentSourceCategoryLayerType.External, key));

        result.Errors.Should().Contain(error => error.PropertyName == nameof(ContentSourceCategoryRefModel.Key));
    }

    [Fact]
    public void Validate_ShouldFail_WhenTheKeyIsLongerThan128Characters()
    {
        var long128 = Validator.Validate(new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), ContentSourceCategoryLayerType.External, new string('A', 128)));
        var long129 = Validator.Validate(new ContentSourceCategoryRefModel(new ContentSourceKey("olx_uz_website"), ContentSourceCategoryLayerType.External, new string('A', 129)));

        long128.IsValid.Should().BeTrue();
        long129.Errors.Should().Contain(error => error.PropertyName == nameof(ContentSourceCategoryRefModel.Key));
    }

    [Fact]
    public void Validate_ShouldFail_ForANullRef()
    {
        Validator.Validate((ContentSourceCategoryRefModel)null!).Errors.Should().ContainSingle().Which.ErrorMessage.Should().Contain("category reference");
    }
}
