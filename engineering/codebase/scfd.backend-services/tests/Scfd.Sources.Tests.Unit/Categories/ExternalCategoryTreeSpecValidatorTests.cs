using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins the rules a post source's own category tree specification must meet before a tree loads from it.</summary>
public sealed class ExternalCategoryTreeSpecValidatorTests
{
    private static readonly ExternalCategoryTreeSpecValidator Validator = new();

    [Fact]
    public void Validate_ShouldPass_TheFixtureTree()
    {
        Validator.Validate(CategoryFixture.ExternalSpec()).IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_ShouldAcceptDepthSix_AndRefuseDepthSeven()
    {
        Validator.Validate(Spec(Chain(6))).IsValid.Should().BeTrue();

        Messages(Spec(Chain(7))).Should().ContainMatch("*within 6 levels*");
    }

    [Fact]
    public void Validate_ShouldFail_WhenAParentIsMissing()
    {
        Messages(Spec([Node("a"), Node("b/c")])).Should().ContainMatch("*'b/c'*parent 'b'*");
    }

    [Fact]
    public void Validate_ShouldFail_WhenAKeyRepeats()
    {
        Messages(Spec([Node("a"), Node("a", "2", "/a-2/")])).Should().ContainMatch("*key 'a' repeats*");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("/a")]
    [InlineData("a/")]
    [InlineData("a//b")]
    [InlineData("A")]
    [InlineData("a_b")]
    [InlineData("a--b")]
    [InlineData("a/b.c")]
    public void Validate_ShouldFail_WhenAKeyIsBlankOrNotLowercaseEnglishKebabCase(string key)
    {
        var result = Validator.Validate(Spec([Node("a"), Node(key, "2", "/b/")]));

        result.Errors.Should().Contain(error => error.PropertyName == "Categories[1].Key");
    }

    [Fact]
    public void Validate_ShouldFail_WhenANativeIdRepeats()
    {
        Messages(Spec([Node("a", "1", "/a/"), Node("b", "1", "/b/")])).Should().ContainMatch("*native id '1'*'b'*");
    }

    [Fact]
    public void Validate_ShouldFail_WhenARouteRepeats()
    {
        Messages(Spec([Node("a", "1", "/a/"), Node("b", "2", "/a")])).Should().ContainMatch("*route '/a'*'b'*repeats*");
    }

    [Theory]
    [InlineData("https://www.example.com/a/")]
    [InlineData("https://www.olx.uz/a/")]
    [InlineData("//www.example.com/a/")]
    public void Validate_ShouldFail_WhenARouteIsNotARelativePath(string route)
    {
        Messages(Spec([Node("a", "1", route)])).Should().ContainMatch($"*route '{route}'*'a'*not a relative path*");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" olx_uz_website")]
    [InlineData("olx-uz")]
    [InlineData("OLX_UZ")]
    public void Validate_ShouldFail_WhenThePostSourceKeyIsNotTrimmedSnakeCase(string key)
    {
        var result = Validator.Validate(CategoryFixture.ExternalSpec() with { PostSourceKey = key });

        result.Errors.Should().Contain(error => error.PropertyName == nameof(ExternalCategoryTreeSpec.PostSourceKey));
    }

    [Fact]
    public void Validate_ShouldFail_WhenThePostSourceKeyIsTooLong()
    {
        var result = Validator.Validate(CategoryFixture.ExternalSpec() with { PostSourceKey = new string('a', 129) });

        result.Errors.Should().Contain(error => error.PropertyName == nameof(ExternalCategoryTreeSpec.PostSourceKey));
    }

    [Fact]
    public void Validate_ShouldFail_ForANullSpec()
    {
        Validator.Validate((ExternalCategoryTreeSpec)null!).Errors.Should().ContainSingle().Which.ErrorMessage.Should().Contain("category tree specification");
    }

    private static string[] Messages(ExternalCategoryTreeSpec spec)
    {
        return [.. Validator.Validate(spec).Errors.Select(error => error.ErrorMessage)];
    }

    private static ExternalCategoryTreeSpec Spec(ExternalCategorySpec[] categories)
    {
        return CategoryFixture.ExternalSpec() with { Categories = categories };
    }

    private static ExternalCategorySpec[] Chain(int depth)
    {
        return Enumerable.Range(1, depth)
            .Select(level => Node(string.Join('/', Enumerable.Range(1, level).Select(segment => $"s{segment}")), level.ToString(), $"/s{level}/"))
            .ToArray();
    }

    private static ExternalCategorySpec Node(string key, string nativeId = "1", string route = "/a/")
    {
        return CategoryFixture.Node(key, nativeId, route);
    }
}
