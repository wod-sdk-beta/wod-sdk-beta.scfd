using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins the rules a post source's internal tree and its map onto the source's own tree must meet before a map
/// builds from them.</summary>
public sealed class CategoryMapSpecValidatorTests
{
    private static readonly CategoryMapSpecValidator Validator = new();

    [Fact]
    public void Validate_ShouldPass_TheFixtureMap()
    {
        Validator.Validate(CategoryFixture.MapSpec()).IsValid.Should().BeTrue();
    }

    public static TheoryData<string, string> Failures()
    {
        return new TheoryData<string, string>
        {
            { "unknown merge", "*'real-estate/garages'*external tree lacks*" },
            { "merged twice", "*'real-estate/land' is merged twice*" },
            { "merge under merge", "*merge 'real-estate/apartments/sale'*under the merge 'real-estate/apartments'*" },
            { "unknown deal", "*deal of 'real-estate/garages'*lacks*" },
            { "deal under deal", "*deal of 'real-estate/daily-rent/houses'*under the deal of 'real-estate/daily-rent'*" },
            { "unknown exclusion", "*exclusion 'real-estate/garages'*lacks*" },
            { "merge under exclusion", "*merge 'real-estate/land'*excluded category 'real-estate/land'*" },
            { "exclusion under merge", "*excluded category 'real-estate/land/rent'*under the merge 'real-estate/land'*" },
            { "uncovered leaf", "*leaf 'jobs/drivers'*neither merged nor excluded*" },
            { "internal parent missing", "*'real-estate/garages/sheds'*parent 'real-estate/garages'*" },
            { "internal key repeats", "*key 'real-estate/land' repeats*" },
        };
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public void Validate_ShouldFail(string failure, string message)
    {
        var internalNodes = CategoryFixture.InternalNodes().ToList();
        var deals = CategoryFixture.Deals();
        var excluded = CategoryFixture.Excluded().ToList();

        switch (failure)
        {
            case "unknown merge":
                internalNodes.Add(CategoryFixture.Internal("garages", "real-estate/garages"));
                break;
            case "merged twice":
                internalNodes.Add(CategoryFixture.Internal("land", "real-estate/land"));
                break;
            case "merge under merge":
                internalNodes.Add(CategoryFixture.Internal("apartment-sales", "real-estate/apartments/sale"));
                break;
            case "unknown deal":
                deals["real-estate/garages"] = CategoryDealType.Rent;
                break;
            case "deal under deal":
                deals["real-estate/daily-rent/houses"] = CategoryDealType.Daily;
                break;
            case "unknown exclusion":
                excluded.Add("real-estate/garages");
                break;
            case "merge under exclusion":
                excluded.Add("real-estate/land");
                break;
            case "exclusion under merge":
                excluded.Add("real-estate/land/rent");
                break;
            case "uncovered leaf":
                excluded.Clear();
                break;
            case "internal parent missing":
                internalNodes.Add(CategoryFixture.Internal("real-estate/garages/sheds"));
                break;
            case "internal key repeats":
                internalNodes.Add(CategoryFixture.Internal("real-estate/land"));
                break;
        }

        var result = Validator.Validate(CategoryFixture.MapSpec() with
        {
            InternalCategories = internalNodes,
            Deals = deals,
            Excluded = excluded,
        });

        result.Errors.Select(error => error.ErrorMessage).Should().ContainMatch(message);
    }

    [Fact]
    public void Validate_ShouldFail_WhenADealIsNotADefinedValue()
    {
        var deals = CategoryFixture.Deals();
        deals["real-estate/land/sale"] = (CategoryDealType)99;

        var result = Validator.Validate(CategoryFixture.MapSpec() with { Deals = deals });

        result.Errors.Should().Contain(error => error.PropertyName.StartsWith("Deals[") && error.PropertyName.EndsWith(".Value"));
    }

    [Fact]
    public void Validate_ShouldReportAnInvalidExternalTree_UnderTheExternalMember()
    {
        var external = CategoryFixture.ExternalSpec() with { PostSourceKey = "olx-uz" };

        var result = Validator.Validate(CategoryFixture.MapSpec() with { External = external });

        result.Errors.Should().Contain(error => error.PropertyName == "External.PostSourceKey");
    }

    [Fact]
    public void Validate_ShouldFail_ForANullSpec()
    {
        Validator.Validate((CategoryMapSpec)null!).Errors.Should().ContainSingle().Which.ErrorMessage.Should().Contain("category map specification");
    }
}
