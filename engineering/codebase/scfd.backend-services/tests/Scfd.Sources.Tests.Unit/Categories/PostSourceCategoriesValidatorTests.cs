using AwesomeAssertions;
using FluentValidation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSourceCategories.Validators;

namespace Scfd.Sources.Tests.Unit.Categories;

/// <summary>Pins the nine rules a registry's category declarations must meet, over a small pair of enums: a valid
/// registry, then one broken declaration for each rule.</summary>
public sealed class PostSourceCategoriesValidatorTests
{
    private static readonly Uri SourceUrl = new("https://www.shop.example/");

    private static readonly PostSourceCategoriesValidator<PetExternal, PetInternal> Validator = new();

    private static readonly ExternalCategory<PetExternal>[] ValidExternals =
    [
        new(PetExternal.Animals, "/animals/"),
        new(PetExternal.Dogs, "/animals/dogs/"),
        new(PetExternal.Puppies, "/animals/dogs/puppies/"),
        new(PetExternal.Cats, "/animals/cats/"),
        new(PetExternal.Food, "/food/"),
        new(PetExternal.Toys, "/toys/"),
        new(PetExternal.Gifts, "/gifts/"),
    ];

    private static readonly InternalCategory<PetInternal>[] ValidInternals =
    [
        new(PetInternal.Store, null),
        new(PetInternal.Pets, PetInternal.Store),
        new(PetInternal.Goods, PetInternal.Store),
        new(PetInternal.Playthings, PetInternal.Store),
    ];

    private static readonly Dictionary<PetInternal, PetExternal[]> ValidMap = new()
    {
        [PetInternal.Pets] = [PetExternal.Dogs, PetExternal.Cats],
        [PetInternal.Goods] = [PetExternal.Food],
        [PetInternal.Playthings] = [PetExternal.Toys, PetExternal.Gifts],
    };

    [Fact]
    public void Validate_ShouldPass_ARegistryWhoseDeclarationsAreWholeAndConsistent()
    {
        var result = Validate();

        result.IsValid.Should().BeTrue(string.Join(' ', result.Errors.Select(error => error.ErrorMessage)));
    }

    [Fact]
    public void Validate_ShouldFail_ForNoRegistry()
    {
        var result = Validator.Validate((PostSourceCategories<PetExternal, PetInternal>)null!);

        result.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Contain("post source categories");
    }

    [Fact]
    public void Rule1_ShouldFail_WhenAnExternalMemberIsNotDeclared()
    {
        var result = Validate(externals: ValidExternals.Where(row => row.Category != PetExternal.Animals));

        ShouldFailOnce(result, "ExternalDeclaredOnce", "Externals", "Animals");
    }

    [Fact]
    public void Rule1_ShouldFail_WhenAnExternalMemberIsDeclaredTwice()
    {
        var result = Validate(externals: [.. ValidExternals, new(PetExternal.Cats, "/cats/")]);

        ShouldFailOnce(result, "ExternalDeclaredOnce", "Externals", "Cats", "2 times");
    }

    [Fact]
    public void Rule1_ShouldFail_WhenARowNamesNoMemberOfTheEnum()
    {
        var result = Validate(externals: [.. ValidExternals, new((PetExternal)99, "/ghost/")]);

        ShouldFailOnce(result, "ExternalDeclaredOnce", "Externals", "99", nameof(PetExternal));
    }

    [Theory]
    [InlineData("https://www.shop.example/food/")]
    [InlineData("http://other.example/food/")]
    public void Rule2_ShouldFail_WhenARouteIsNotARelativePath(string route)
    {
        var result = Validate(externals: WithRoute(PetExternal.Food, route));

        ShouldFailOnce(result, "ExternalRouteRelative", "Externals", "Food", route);
    }

    [Fact]
    public void Rule3_ShouldFail_WhenTwoRoutesAreTheSameAfterNormalisation()
    {
        var result = Validate(externals: WithRoute(PetExternal.Toys, "/food"));

        ShouldFailOnce(result, "ExternalRouteUnique", "Externals", "Food", "Toys", "/food");
    }

    [Fact]
    public void Rule4_ShouldFail_WhenAnInternalMemberIsNotDeclared()
    {
        var map = new Dictionary<PetInternal, PetExternal[]>(ValidMap)
        {
            [PetInternal.Playthings] = [PetExternal.Toys, PetExternal.Gifts, PetExternal.Food],
        };

        var result = Validate(internals: ValidInternals.Where(row => row.Category != PetInternal.Goods), map: map);

        ShouldFailOnce(result, "InternalDeclaredOnce", "Internals", "Goods");
    }

    [Fact]
    public void Rule4_ShouldFail_WhenAnInternalMemberIsDeclaredTwice()
    {
        var result = Validate(internals: [.. ValidInternals, new(PetInternal.Pets, PetInternal.Goods)]);

        ShouldFailOnce(result, "InternalDeclaredOnce", "Internals", "Pets", "2 times");
    }

    [Fact]
    public void Rule4_ShouldFail_WhenARowNamesNoMemberOfTheEnum()
    {
        var result = Validate(internals: [.. ValidInternals, new((PetInternal)99, PetInternal.Store)]);

        ShouldFailOnce(result, "InternalDeclaredOnce", "Internals", "99", nameof(PetInternal));
    }

    [Fact]
    public void Rule5_ShouldFail_WhenAParentIsNotADeclaredMember()
    {
        var result = Validate(internals: WithParent(PetInternal.Pets, (PetInternal)42));

        ShouldFailOnce(result, "InternalParentValid", "Internals", "42", "Pets");
    }

    [Fact]
    public void Rule5_ShouldFail_WhenAMemberIsItsOwnParent()
    {
        var result = Validate(internals: WithParent(PetInternal.Goods, PetInternal.Goods));

        ShouldFailOnce(result, "InternalParentValid", "Internals", "Goods", "its own");
    }

    [Fact]
    public void Rule5_ShouldFail_WhenAParentChainLoops()
    {
        var result = Validate(internals: WithParent(PetInternal.Store, PetInternal.Goods));

        var loops = result.Errors.Where(error => error.ErrorMessage.Contains("loop")).ToList();

        var error = loops.Should().ContainSingle().Which;

        error.ErrorCode.Should().Be("InternalParentValid");
        error.PropertyName.Should().Be("Internals");
        error.ErrorMessage.Should().ContainAll("Store", "Goods");
    }

    [Fact]
    public void Rule6_ShouldFail_WhenAParentMapsAnExternal()
    {
        var map = new Dictionary<PetInternal, PetExternal[]>(ValidMap)
        {
            [PetInternal.Store] = [PetExternal.Gifts],
            [PetInternal.Playthings] = [PetExternal.Toys],
        };

        var result = Validate(map: map);

        ShouldFailOnce(result, "MapperLeafOnly", "Mapper", "Store", "children");
    }

    [Fact]
    public void Rule6_ShouldFail_WhenALeafMapsNothing()
    {
        var map = new Dictionary<PetInternal, PetExternal[]>(ValidMap)
        {
            [PetInternal.Goods] = [PetExternal.Food, PetExternal.Toys, PetExternal.Gifts],
        };
        map.Remove(PetInternal.Playthings);

        var result = Validate(map: map);

        ShouldFailOnce(result, "MapperLeafOnly", "Mapper", "Playthings", "leaf");
    }

    [Fact]
    public void Rule6_ShouldFail_WhenALeafMapsAnExternalTheRegistryDoesNotDeclare()
    {
        var map = new Dictionary<PetInternal, PetExternal[]>(ValidMap)
        {
            [PetInternal.Playthings] = [PetExternal.Toys, PetExternal.Gifts, (PetExternal)99],
        };

        var result = Validate(map: map);

        ShouldFailOnce(result, "MapperLeafOnly", "Mapper", "99", "Playthings");
    }

    [Fact]
    public void Rule7_ShouldFail_WhenTwoLeavesMapTheSameExternal()
    {
        var map = new Dictionary<PetInternal, PetExternal[]>(ValidMap)
        {
            [PetInternal.Goods] = [PetExternal.Food, PetExternal.Toys],
        };

        var result = Validate(map: map);

        ShouldFailOnce(result, "MapperExternalOnce", "Mapper", "Toys", "Goods", "Playthings");
    }

    [Fact]
    public void Rule7_ShouldFail_WhenOneLeafMapsAnExternalTwice()
    {
        var map = new Dictionary<PetInternal, PetExternal[]>(ValidMap)
        {
            [PetInternal.Playthings] = [PetExternal.Toys, PetExternal.Toys, PetExternal.Gifts],
        };

        var result = Validate(map: map);

        ShouldFailOnce(result, "MapperExternalOnce", "Mapper", "Toys", "Playthings");
    }

    [Fact]
    public void Rule8_ShouldFail_WhenAMappedExternalNestsUnderAnotherMappedExternal()
    {
        var map = new Dictionary<PetInternal, PetExternal[]>(ValidMap)
        {
            [PetInternal.Pets] = [PetExternal.Dogs, PetExternal.Cats, PetExternal.Puppies],
        };

        var result = Validate(map: map);

        ShouldFailOnce(result, "MapperExternalNotNested", "Mapper", "Puppies", "Dogs");
    }

    [Fact]
    public void Rule9_ShouldFail_WhenAnExternalLeafIsCoveredByNoMappedExternal()
    {
        var map = new Dictionary<PetInternal, PetExternal[]>(ValidMap)
        {
            [PetInternal.Pets] = [PetExternal.Dogs],
        };

        var result = Validate(map: map);

        ShouldFailOnce(result, "MapperExternalLeafCovered", "Mapper", "Cats");
    }

    [Fact]
    public void Rule9_ShouldPass_ALeafCoveredByAMappedExternalAboveIt()
    {
        var map = new Dictionary<PetInternal, PetExternal[]>(ValidMap)
        {
            [PetInternal.Pets] = [PetExternal.Animals],
        };

        Validate(map: map).IsValid.Should().BeTrue();
    }

    private static ValidationResult Validate(
        IEnumerable<ExternalCategory<PetExternal>>? externals = null,
        IEnumerable<InternalCategory<PetInternal>>? internals = null,
        IReadOnlyDictionary<PetInternal, PetExternal[]>? map = null)
    {
        var registry = new PostSourceCategories<PetExternal, PetInternal>(
            SourceUrl,
            [.. externals ?? ValidExternals],
            [.. internals ?? ValidInternals],
            new DictionaryCategoryMapper<PetInternal, PetExternal>(map ?? ValidMap));

        return Validator.Validate(registry);
    }

    private static IEnumerable<ExternalCategory<PetExternal>> WithRoute(PetExternal member, string route)
    {
        return ValidExternals.Select(row => row.Category == member ? row with { Route = route } : row);
    }

    private static IEnumerable<InternalCategory<PetInternal>> WithParent(PetInternal member, PetInternal parent)
    {
        return ValidInternals.Select(row => row.Category == member ? row with { Parent = parent } : row);
    }

    private static void ShouldFailOnce(ValidationResult result, string code, string member, params string[] named)
    {
        var error = result.Errors.Should().ContainSingle().Which;

        error.ErrorCode.Should().Be(code);
        error.PropertyName.Should().Be(member);
        error.ErrorMessage.Should().ContainAll(named);
    }

    public enum PetExternal
    {
        Animals = 1,
        Dogs,
        Puppies,
        Cats,
        Food,
        Toys,
        Gifts,
    }

    public enum PetInternal
    {
        Store = 1,
        Pets,
        Goods,
        Playthings,
    }
}
