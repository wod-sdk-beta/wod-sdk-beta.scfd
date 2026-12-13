using System.Text.RegularExpressions;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;

namespace Eca.Abstractions.Tests.Unit.Categories;

/// <summary>Pins the route format ECA holds every external content source category to.</summary>
public sealed class ContentSourceCategoryConstantsTests
{
    [Theory]
    [InlineData("/rabota/")]
    [InlineData("/nedvizhimost/kvartiry/prodazha/")]
    [InlineData("/pet-food/dry_food/")]
    [InlineData("/o2/3d/")]
    public void RoutePattern_ShouldAccept_LowercaseSlugSegmentsBetweenALeadingAndATrailingSlash(string route)
    {
        Regex.IsMatch(route, ContentSourceCategoryConstants.RoutePattern).Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("/")]
    [InlineData("//")]
    [InlineData("/rabota")]
    [InlineData("rabota/")]
    [InlineData("/Rabota/")]
    [InlineData("/rabota//voditeli/")]
    [InlineData("/rabota/?page=2")]
    [InlineData("https://www.olx.uz/rabota/")]
    [InlineData("/phones/\n")]
    public void RoutePattern_ShouldRefuse_AnythingElse(string route)
    {
        Regex.IsMatch(route, ContentSourceCategoryConstants.RoutePattern).Should().BeFalse();
    }
}
