using AwesomeAssertions;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Attributes;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Registries;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins the eight rules for a registry's category attributes, one broken declaration each.</summary>
public sealed class PostSourceCategoryRegistryValidatorTests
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
        var validator = new PostSourceCategoryRegistryValidator<PetExternalType, PetInternalType>();

        var result = validator.Validate((PostSourceCategoryRegistry<PetExternalType, PetInternalType>)null!);

        result.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Contain("post source categories");
    }

    [Fact]
    public void Rule1_ShouldFail_WhenAnExternalMemberCarriesNoRoute()
    {
        var result = Validate<UnroutedExternalType, BareInternalType>();

        ShouldFailOnce(result, "ExternalRouteDeclared", "Routes", "Animals", "[PostSourceCategoryRoute(");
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

        ShouldFailOnce(result, "InternalParentValid", "Parents", "Goods", "its own", "[PostSourceParentCategory]");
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
    public void Rule5_ShouldFail_WhenAParentCarriesPostSourceExternalCategories()
    {
        var result = Validate<PetExternalType, ParentMapsInternalType>();

        ShouldFailOnce(result, "MappingLeafOnly", "Mappings", "Store", "children", "[PostSourceExternalCategories]");
    }

    [Fact]
    public void Rule5_ShouldFail_WhenALeafCarriesNoPostSourceExternalCategories()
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
        var registry = new PostSourceCategoryRegistry<TExternal, TInternal>(SourceUrl);

        return new PostSourceCategoryRegistryValidator<TExternal, TInternal>().Validate(registry);
    }

    private static void ShouldFailOnce(ValidationResult result, string code, string member, params string[] named)
    {
        var error = result.Errors.Where(failure => failure.ErrorCode == code).Should().ContainSingle().Which;

        error.PropertyName.Should().Be(member);
        error.ErrorMessage.Should().ContainAll(named);
    }

    public enum PetExternalType
    {
        [PostSourceCategoryRoute("/animals/")]
        Animals = 1,

        [PostSourceCategoryRoute("/animals/dogs/")]
        Dogs,

        [PostSourceCategoryRoute("/animals/dogs/puppies/")]
        Puppies,

        [PostSourceCategoryRoute("/animals/cats/")]
        Cats,

        [PostSourceCategoryRoute("/food/")]
        Food,

        [PostSourceCategoryRoute("/toys/")]
        Toys,

        [PostSourceCategoryRoute("/gifts/")]
        Gifts,
    }

    public enum PetInternalType
    {
        Store = 1,

        [PostSourceParentCategory(PetInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [PostSourceParentCategory(PetInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Food)]
        Goods,

        [PostSourceParentCategory(PetInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum UnroutedExternalType
    {
        Animals = 1,

        [PostSourceCategoryRoute("/animals/dogs/")]
        Dogs,
    }

    public enum AbsoluteExternalType
    {
        [PostSourceCategoryRoute("https://www.shop.example/food/")]
        Food = 1,

        [PostSourceCategoryRoute("http://other.example/food/")]
        Toys,

        [PostSourceCategoryRoute("/gifts/")]
        Gifts,
    }

    public enum SharedRouteExternalType
    {
        [PostSourceCategoryRoute("/food/")]
        Food = 1,

        [PostSourceCategoryRoute("/food")]
        Toys,

        [PostSourceCategoryRoute("/gifts/")]
        Gifts,
    }

    public enum BareInternalType
    {
        Store = 1,
    }

    public enum SelfParentInternalType
    {
        Store = 1,

        [PostSourceParentCategory(SelfParentInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [PostSourceParentCategory(SelfParentInternalType.Goods)]
        [PostSourceExternalCategories(PetExternalType.Food)]
        Goods,

        [PostSourceParentCategory(SelfParentInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum LoopInternalType
    {
        [PostSourceParentCategory(LoopInternalType.Goods)]
        Store = 1,

        [PostSourceParentCategory(LoopInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [PostSourceParentCategory(LoopInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Food)]
        Goods,

        [PostSourceParentCategory(LoopInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum ParentMapsInternalType
    {
        [PostSourceExternalCategories(PetExternalType.Gifts)]
        Store = 1,

        [PostSourceParentCategory(ParentMapsInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [PostSourceParentCategory(ParentMapsInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Food)]
        Goods,

        [PostSourceParentCategory(ParentMapsInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Toys)]
        Playthings,
    }

    public enum UnmappedLeafInternalType
    {
        Store = 1,

        [PostSourceParentCategory(UnmappedLeafInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [PostSourceParentCategory(UnmappedLeafInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Food, PetExternalType.Toys, PetExternalType.Gifts)]
        Goods,

        [PostSourceParentCategory(UnmappedLeafInternalType.Store)]
        Playthings,
    }

    public enum EmptyListInternalType
    {
        Store = 1,

        [PostSourceParentCategory(EmptyListInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [PostSourceParentCategory(EmptyListInternalType.Store)]
        [PostSourceExternalCategories]
        Goods,

        [PostSourceParentCategory(EmptyListInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Food, PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum TwiceAcrossInternalType
    {
        Store = 1,

        [PostSourceParentCategory(TwiceAcrossInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [PostSourceParentCategory(TwiceAcrossInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Food, PetExternalType.Toys)]
        Goods,

        [PostSourceParentCategory(TwiceAcrossInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum TwiceWithinInternalType
    {
        Store = 1,

        [PostSourceParentCategory(TwiceWithinInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [PostSourceParentCategory(TwiceWithinInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Food)]
        Goods,

        [PostSourceParentCategory(TwiceWithinInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Toys, PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum NestedInternalType
    {
        Store = 1,

        [PostSourceParentCategory(NestedInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Dogs, PetExternalType.Cats, PetExternalType.Puppies)]
        Pets,

        [PostSourceParentCategory(NestedInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Food)]
        Goods,

        [PostSourceParentCategory(NestedInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum UncoveredInternalType
    {
        Store = 1,

        [PostSourceParentCategory(UncoveredInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Dogs)]
        Pets,

        [PostSourceParentCategory(UncoveredInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Food)]
        Goods,

        [PostSourceParentCategory(UncoveredInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum CoveredAboveInternalType
    {
        Store = 1,

        [PostSourceParentCategory(CoveredAboveInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Animals)]
        Pets,

        [PostSourceParentCategory(CoveredAboveInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Food)]
        Goods,

        [PostSourceParentCategory(CoveredAboveInternalType.Store)]
        [PostSourceExternalCategories(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }
}
