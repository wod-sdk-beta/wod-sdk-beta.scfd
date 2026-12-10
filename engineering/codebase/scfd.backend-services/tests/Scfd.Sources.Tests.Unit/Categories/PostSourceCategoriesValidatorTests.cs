using AwesomeAssertions;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins the eight rules a registry's category attributes must meet, over small pairs of enums: a valid registry,
/// then one broken declaration for each rule.</summary>
public sealed class PostSourceCategoriesValidatorTests
{
    private static readonly Uri SourceUrl = new("https://www.shop.example/");

    [Fact]
    public void Validate_ShouldPass_ARegistryWhoseDeclarationsAreWholeAndConsistent()
    {
        var result = Validate<PetExternalType, PetInternalType>();

        result.IsValid.Should().BeTrue(string.Join(' ', result.Errors.Select(error => error.ErrorMessage)));
    }

    [Fact]
    public void Validate_ShouldFail_ForNoRegistry()
    {
        var validator = new PostSourceCategoriesValidator<PetExternalType, PetInternalType>();

        var result = validator.Validate((PostSourceCategories<PetExternalType, PetInternalType>)null!);

        result.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Contain("post source categories");
    }

    [Fact]
    public void Rule1_ShouldFail_WhenAnExternalMemberCarriesNoRoute()
    {
        var result = Validate<UnroutedExternalType, BareInternalType>();

        ShouldFailOnce(result, "ExternalRouteDeclared", "Routes", "Animals", "[CategoryRoute(");
    }

    [Fact]
    public void Rule2_ShouldFail_WhenARouteIsNotARelativePath()
    {
        var result = Validate<AbsoluteExternalType, BareInternalType>();

        var errors = result.Errors.Where(error => error.ErrorCode == "ExternalRouteRelative").ToList();

        errors.Should().HaveCount(2).And.OnlyContain(error => error.PropertyName == "Routes");
        errors.Select(error => error.ErrorMessage).Should().Contain(message => message.Contains("Food") && message.Contains("https://www.shop.example/food/"))
            .And.Contain(message => message.Contains("Toys") && message.Contains("http://other.example/food/"));
    }

    [Fact]
    public void Rule3_ShouldFail_WhenTwoRoutesAreTheSameAfterNormalisation()
    {
        var result = Validate<SharedRouteExternalType, BareInternalType>();

        ShouldFailOnce(result, "ExternalRouteUnique", "Routes", "Food", "Toys", "/food");
    }

    [Fact]
    public void Rule4_ShouldFail_WhenAMemberIsItsOwnParent()
    {
        var result = Validate<PetExternalType, SelfParentInternalType>();

        ShouldFailOnce(result, "InternalParentValid", "Parents", "Goods", "its own", "[ParentCategory]");
    }

    [Fact]
    public void Rule4_ShouldFail_WhenAParentChainLoops()
    {
        var result = Validate<PetExternalType, LoopInternalType>();

        var loops = result.Errors.Where(error => error.ErrorMessage.Contains("loop")).ToList();

        var error = loops.Should().ContainSingle().Which;

        error.ErrorCode.Should().Be("InternalParentValid");
        error.PropertyName.Should().Be("Parents");
        error.ErrorMessage.Should().ContainAll("Store", "Goods");
    }

    [Fact]
    public void Rule5_ShouldFail_WhenAParentCarriesExternalCategories()
    {
        var result = Validate<PetExternalType, ParentMapsInternalType>();

        ShouldFailOnce(result, "MappingLeafOnly", "Mappings", "Store", "children", "[ExternalCategories]");
    }

    [Fact]
    public void Rule5_ShouldFail_WhenALeafCarriesNoExternalCategories()
    {
        var result = Validate<PetExternalType, UnmappedLeafInternalType>();

        ShouldFailOnce(result, "MappingLeafOnly", "Mappings", "Playthings", "leaf");
    }

    [Fact]
    public void Rule5_ShouldFail_WhenALeafNamesNoExternalCategory()
    {
        var result = Validate<PetExternalType, EmptyListInternalType>();

        ShouldFailOnce(result, "MappingLeafOnly", "Mappings", "Goods", "leaf");
    }

    [Fact]
    public void Rule6_ShouldFail_WhenTwoLeavesMapTheSameExternal()
    {
        var result = Validate<PetExternalType, TwiceAcrossInternalType>();

        ShouldFailOnce(result, "MappingExternalOnce", "Mappings", "Toys", "Goods", "Playthings");
    }

    [Fact]
    public void Rule6_ShouldFail_WhenOneLeafMapsAnExternalTwice()
    {
        var result = Validate<PetExternalType, TwiceWithinInternalType>();

        ShouldFailOnce(result, "MappingExternalOnce", "Mappings", "Toys", "Playthings");
    }

    [Fact]
    public void Rule7_ShouldFail_WhenAMappedExternalNestsUnderAnotherMappedExternal()
    {
        var result = Validate<PetExternalType, NestedInternalType>();

        ShouldFailOnce(result, "MappingExternalNotNested", "Mappings", "Puppies", "Dogs");
    }

    [Fact]
    public void Rule8_ShouldFail_WhenAnExternalLeafIsCoveredByNoMappedExternal()
    {
        var result = Validate<PetExternalType, UncoveredInternalType>();

        ShouldFailOnce(result, "MappingExternalLeafCovered", "Mappings", "Cats");
    }

    [Fact]
    public void Rule8_ShouldPass_ALeafCoveredByAMappedExternalAboveIt()
    {
        Validate<PetExternalType, CoveredAboveInternalType>().IsValid.Should().BeTrue();
    }

    private static ValidationResult Validate<TExternal, TInternal>()
        where TExternal : struct, Enum
        where TInternal : struct, Enum
    {
        var registry = new PostSourceCategories<TExternal, TInternal>(SourceUrl);

        return new PostSourceCategoriesValidator<TExternal, TInternal>().Validate(registry);
    }

    private static void ShouldFailOnce(ValidationResult result, string code, string member, params string[] named)
    {
        var error = result.Errors.Where(failure => failure.ErrorCode == code).Should().ContainSingle().Which;

        error.PropertyName.Should().Be(member);
        error.ErrorMessage.Should().ContainAll(named);
    }

    public enum PetExternalType
    {
        [CategoryRoute("/animals/")]
        Animals = 1,

        [CategoryRoute("/animals/dogs/")]
        Dogs,

        [CategoryRoute("/animals/dogs/puppies/")]
        Puppies,

        [CategoryRoute("/animals/cats/")]
        Cats,

        [CategoryRoute("/food/")]
        Food,

        [CategoryRoute("/toys/")]
        Toys,

        [CategoryRoute("/gifts/")]
        Gifts,
    }

    public enum PetInternalType
    {
        Store = 1,

        [ParentCategory(PetInternalType.Store)]
        [ExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ParentCategory(PetInternalType.Store)]
        [ExternalCategories(PetExternalType.Food)]
        Goods,

        [ParentCategory(PetInternalType.Store)]
        [ExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum UnroutedExternalType
    {
        Animals = 1,

        [CategoryRoute("/animals/dogs/")]
        Dogs,
    }

    public enum AbsoluteExternalType
    {
        [CategoryRoute("https://www.shop.example/food/")]
        Food = 1,

        [CategoryRoute("http://other.example/food/")]
        Toys,

        [CategoryRoute("/gifts/")]
        Gifts,
    }

    public enum SharedRouteExternalType
    {
        [CategoryRoute("/food/")]
        Food = 1,

        [CategoryRoute("/food")]
        Toys,

        [CategoryRoute("/gifts/")]
        Gifts,
    }

    public enum BareInternalType
    {
        Store = 1,
    }

    public enum SelfParentInternalType
    {
        Store = 1,

        [ParentCategory(SelfParentInternalType.Store)]
        [ExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ParentCategory(SelfParentInternalType.Goods)]
        [ExternalCategories(PetExternalType.Food)]
        Goods,

        [ParentCategory(SelfParentInternalType.Store)]
        [ExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum LoopInternalType
    {
        [ParentCategory(LoopInternalType.Goods)]
        Store = 1,

        [ParentCategory(LoopInternalType.Store)]
        [ExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ParentCategory(LoopInternalType.Store)]
        [ExternalCategories(PetExternalType.Food)]
        Goods,

        [ParentCategory(LoopInternalType.Store)]
        [ExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum ParentMapsInternalType
    {
        [ExternalCategories(PetExternalType.Gifts)]
        Store = 1,

        [ParentCategory(ParentMapsInternalType.Store)]
        [ExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ParentCategory(ParentMapsInternalType.Store)]
        [ExternalCategories(PetExternalType.Food)]
        Goods,

        [ParentCategory(ParentMapsInternalType.Store)]
        [ExternalCategories(PetExternalType.Toys)]
        Playthings,
    }

    public enum UnmappedLeafInternalType
    {
        Store = 1,

        [ParentCategory(UnmappedLeafInternalType.Store)]
        [ExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ParentCategory(UnmappedLeafInternalType.Store)]
        [ExternalCategories(PetExternalType.Food, PetExternalType.Toys, PetExternalType.Gifts)]
        Goods,

        [ParentCategory(UnmappedLeafInternalType.Store)]
        Playthings,
    }

    public enum EmptyListInternalType
    {
        Store = 1,

        [ParentCategory(EmptyListInternalType.Store)]
        [ExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ParentCategory(EmptyListInternalType.Store)]
        [ExternalCategories]
        Goods,

        [ParentCategory(EmptyListInternalType.Store)]
        [ExternalCategories(PetExternalType.Food, PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum TwiceAcrossInternalType
    {
        Store = 1,

        [ParentCategory(TwiceAcrossInternalType.Store)]
        [ExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ParentCategory(TwiceAcrossInternalType.Store)]
        [ExternalCategories(PetExternalType.Food, PetExternalType.Toys)]
        Goods,

        [ParentCategory(TwiceAcrossInternalType.Store)]
        [ExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum TwiceWithinInternalType
    {
        Store = 1,

        [ParentCategory(TwiceWithinInternalType.Store)]
        [ExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ParentCategory(TwiceWithinInternalType.Store)]
        [ExternalCategories(PetExternalType.Food)]
        Goods,

        [ParentCategory(TwiceWithinInternalType.Store)]
        [ExternalCategories(PetExternalType.Toys, PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum NestedInternalType
    {
        Store = 1,

        [ParentCategory(NestedInternalType.Store)]
        [ExternalCategories(PetExternalType.Dogs, PetExternalType.Cats, PetExternalType.Puppies)]
        Pets,

        [ParentCategory(NestedInternalType.Store)]
        [ExternalCategories(PetExternalType.Food)]
        Goods,

        [ParentCategory(NestedInternalType.Store)]
        [ExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum UncoveredInternalType
    {
        Store = 1,

        [ParentCategory(UncoveredInternalType.Store)]
        [ExternalCategories(PetExternalType.Dogs)]
        Pets,

        [ParentCategory(UncoveredInternalType.Store)]
        [ExternalCategories(PetExternalType.Food)]
        Goods,

        [ParentCategory(UncoveredInternalType.Store)]
        [ExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum CoveredAboveInternalType
    {
        Store = 1,

        [ParentCategory(CoveredAboveInternalType.Store)]
        [ExternalCategories(PetExternalType.Animals)]
        Pets,

        [ParentCategory(CoveredAboveInternalType.Store)]
        [ExternalCategories(PetExternalType.Food)]
        Goods,

        [ParentCategory(CoveredAboveInternalType.Store)]
        [ExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }
}
