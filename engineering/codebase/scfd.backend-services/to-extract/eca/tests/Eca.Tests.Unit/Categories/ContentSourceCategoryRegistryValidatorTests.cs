using AwesomeAssertions;
using FluentValidation.Results;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Attributes;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Registries;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Validators;

namespace Eca.Tests.Unit.Categories;

/// <summary>Pins the eight rules for a registry's category attributes, one broken declaration each.</summary>
public sealed class ContentSourceCategoryRegistryValidatorTests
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
        var validator = new ContentSourceCategoryRegistryValidator<PetExternalType, PetInternalType>();

        var result = validator.Validate((ContentSourceCategoryRegistry<PetExternalType, PetInternalType>)null!);

        result.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Contain("content source categories");
    }

    [Fact]
    public void Rule1_ShouldFail_WhenAnExternalMemberCarriesNoRoute()
    {
        var result = Validate<UnroutedExternalType, BareInternalType>();

        ShouldFailOnce(result, "ExternalRouteDeclared", "Routes", "Animals", "[ContentSourceCategoryRoute(");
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

        ShouldFailOnce(result, "InternalParentValid", "Parents", "Goods", "its own", "[ContentSourceCategoryParent]");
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
    public void Rule5_ShouldFail_WhenAParentCarriesContentSourceCategoryExternals()
    {
        var result = Validate<PetExternalType, ParentMapsInternalType>();

        ShouldFailOnce(result, "MappingLeafOnly", "Mappings", "Store", "children", "[ContentSourceCategoryExternals]");
    }

    [Fact]
    public void Rule5_ShouldFail_WhenALeafCarriesNoContentSourceCategoryExternals()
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
        var registry = new ContentSourceCategoryRegistry<TExternal, TInternal>(SourceUrl);

        return new ContentSourceCategoryRegistryValidator<TExternal, TInternal>().Validate(registry);
    }

    private static void ShouldFailOnce(ValidationResult result, string code, string member, params string[] named)
    {
        var error = result.Errors.Where(failure => failure.ErrorCode == code).Should().ContainSingle().Which;

        error.PropertyName.Should().Be(member);
        error.ErrorMessage.Should().ContainAll(named);
    }

    public enum PetExternalType
    {
        [ContentSourceCategoryRoute("/animals/")]
        Animals = 1,

        [ContentSourceCategoryRoute("/animals/dogs/")]
        Dogs,

        [ContentSourceCategoryRoute("/animals/dogs/puppies/")]
        Puppies,

        [ContentSourceCategoryRoute("/animals/cats/")]
        Cats,

        [ContentSourceCategoryRoute("/food/")]
        Food,

        [ContentSourceCategoryRoute("/toys/")]
        Toys,

        [ContentSourceCategoryRoute("/gifts/")]
        Gifts,
    }

    public enum PetInternalType
    {
        Store = 1,

        [ContentSourceCategoryParent(PetInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ContentSourceCategoryParent(PetInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Food)]
        Goods,

        [ContentSourceCategoryParent(PetInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum UnroutedExternalType
    {
        Animals = 1,

        [ContentSourceCategoryRoute("/animals/dogs/")]
        Dogs,
    }

    public enum AbsoluteExternalType
    {
        [ContentSourceCategoryRoute("https://www.shop.example/food/")]
        Food = 1,

        [ContentSourceCategoryRoute("http://other.example/food/")]
        Toys,

        [ContentSourceCategoryRoute("/gifts/")]
        Gifts,
    }

    public enum SharedRouteExternalType
    {
        [ContentSourceCategoryRoute("/food/")]
        Food = 1,

        [ContentSourceCategoryRoute("/food")]
        Toys,

        [ContentSourceCategoryRoute("/gifts/")]
        Gifts,
    }

    public enum BareInternalType
    {
        Store = 1,
    }

    public enum SelfParentInternalType
    {
        Store = 1,

        [ContentSourceCategoryParent(SelfParentInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ContentSourceCategoryParent(SelfParentInternalType.Goods)]
        [ContentSourceCategoryExternals(PetExternalType.Food)]
        Goods,

        [ContentSourceCategoryParent(SelfParentInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum LoopInternalType
    {
        [ContentSourceCategoryParent(LoopInternalType.Goods)]
        Store = 1,

        [ContentSourceCategoryParent(LoopInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ContentSourceCategoryParent(LoopInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Food)]
        Goods,

        [ContentSourceCategoryParent(LoopInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum ParentMapsInternalType
    {
        [ContentSourceCategoryExternals(PetExternalType.Gifts)]
        Store = 1,

        [ContentSourceCategoryParent(ParentMapsInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ContentSourceCategoryParent(ParentMapsInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Food)]
        Goods,

        [ContentSourceCategoryParent(ParentMapsInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Toys)]
        Playthings,
    }

    public enum UnmappedLeafInternalType
    {
        Store = 1,

        [ContentSourceCategoryParent(UnmappedLeafInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ContentSourceCategoryParent(UnmappedLeafInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Food, PetExternalType.Toys, PetExternalType.Gifts)]
        Goods,

        [ContentSourceCategoryParent(UnmappedLeafInternalType.Store)]
        Playthings,
    }

    public enum EmptyListInternalType
    {
        Store = 1,

        [ContentSourceCategoryParent(EmptyListInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ContentSourceCategoryParent(EmptyListInternalType.Store)]
        [ContentSourceCategoryExternals]
        Goods,

        [ContentSourceCategoryParent(EmptyListInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Food, PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum TwiceAcrossInternalType
    {
        Store = 1,

        [ContentSourceCategoryParent(TwiceAcrossInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ContentSourceCategoryParent(TwiceAcrossInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Food, PetExternalType.Toys)]
        Goods,

        [ContentSourceCategoryParent(TwiceAcrossInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum TwiceWithinInternalType
    {
        Store = 1,

        [ContentSourceCategoryParent(TwiceWithinInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Dogs, PetExternalType.Cats)]
        Pets,

        [ContentSourceCategoryParent(TwiceWithinInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Food)]
        Goods,

        [ContentSourceCategoryParent(TwiceWithinInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Toys, PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum NestedInternalType
    {
        Store = 1,

        [ContentSourceCategoryParent(NestedInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Dogs, PetExternalType.Cats, PetExternalType.Puppies)]
        Pets,

        [ContentSourceCategoryParent(NestedInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Food)]
        Goods,

        [ContentSourceCategoryParent(NestedInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum UncoveredInternalType
    {
        Store = 1,

        [ContentSourceCategoryParent(UncoveredInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Dogs)]
        Pets,

        [ContentSourceCategoryParent(UncoveredInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Food)]
        Goods,

        [ContentSourceCategoryParent(UncoveredInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }

    public enum CoveredAboveInternalType
    {
        Store = 1,

        [ContentSourceCategoryParent(CoveredAboveInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Animals)]
        Pets,

        [ContentSourceCategoryParent(CoveredAboveInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Food)]
        Goods,

        [ContentSourceCategoryParent(CoveredAboveInternalType.Store)]
        [ContentSourceCategoryExternals(PetExternalType.Toys, PetExternalType.Gifts)]
        Playthings,
    }
}
