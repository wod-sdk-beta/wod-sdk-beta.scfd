using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Validators;

namespace Scfd.Tests.Unit.ContentPackages;

/// <summary>Checks how the registered package declarations compose before any sync step runs.</summary>
public sealed class ContentPackageCompositionRulesTests
{
    private static readonly ContentPackageDeclaration Olx = OlxLike();
    private static readonly ContentPackageDeclaration Afisha = AfishaLike();

    [Fact]
    public void Validate_ShouldAcceptEmptyInput()
    {
        ContentPackageCompositionRules.Validate([]).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldAcceptAnOlxLikeAndAnAfishaLikePackage_AloneAndTogetherInEitherOrder()
    {
        ContentPackageCompositionRules.Validate([Olx]).Should().BeNull();
        ContentPackageCompositionRules.Validate([Afisha]).Should().BeNull();
        ContentPackageCompositionRules.Validate([Olx, Afisha]).Should().BeNull();
        ContentPackageCompositionRules.Validate([Afisha, Olx]).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldAcceptTheSameInstanceRegisteredAgain()
    {
        ContentPackageCompositionRules.Validate([Olx, Olx]).Should().BeNull();
        ContentPackageCompositionRules.Validate([Olx, Afisha, Olx, Afisha, Olx]).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldAcceptAPackageWithoutBindings_AndAMissingBindingList()
    {
        var withoutList = Olx with { CategoryBindings = null! };

        ContentPackageCompositionRules.Validate([Afisha]).Should().BeNull();
        ContentPackageCompositionRules.Validate([withoutList, Afisha]).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldAcceptOneIdenticalBindingRepeatedInsideOnePackage()
    {
        var repeated = Package(["market"], [("market_site", "market")],
            Binding<OlxLikeCategoryType>("market_site"), Binding<OlxLikeCategoryType>("market_site"));

        ContentPackageCompositionRules.Validate([repeated]).Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Validate_ShouldRejectAPublisherKeyTwoDistinctPackagesClaim_WhateverTheirValues(bool reversed)
    {
        var other = Package(["olx_uz"], [("olx_uz_other", "olx_uz")]);

        var error = ContentPackageCompositionRules.Validate(Order(reversed, Olx, other));

        var field = Fields(error).Should().ContainSingle().Which;
        field.Code.Should().Be("DuplicatePublisherKey");
        field.Property.Should().Be("Key");
        field.Message.Should().Contain("olx_uz").And.Contain("declaration 0 (olx_uz)").And.Contain("declaration 1 (olx_uz)");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Validate_ShouldRejectACopyOfAPackage_EvenWhenEveryValueIsIdentical(bool reversed)
    {
        var copy = Olx with { };

        var error = ContentPackageCompositionRules.Validate(Order(reversed, Olx, copy));

        Codes(error).Should().Equal("DuplicatePublisherKey", "DuplicateSourceKey");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Validate_ShouldRejectASourceKeyTwoPackagesDeclare(bool reversed)
    {
        var other = Package(["afisha"], [("olx_uz_website", "afisha")]);

        var error = ContentPackageCompositionRules.Validate(Order(reversed, Olx, other));

        var field = Fields(error).Should().ContainSingle().Which;
        field.Code.Should().Be("DuplicateSourceKey");
        field.Property.Should().Be("Key");
        field.Message.Should().Contain("olx_uz_website").And.Contain("declared 2 times").And.Contain("(olx_uz)").And.Contain("(afisha)");
    }

    [Fact]
    public void Validate_ShouldRejectASourceKeyDeclaredTwiceInsideOnePackage()
    {
        var package = Package(["market"], [("market_site", "market"), ("market_site", "market")]);

        var field = Fields(ContentPackageCompositionRules.Validate([package])).Should().ContainSingle().Which;

        field.Code.Should().Be("DuplicateSourceKey");
        field.Message.Should().Contain("market_site").And.Contain("declared 2 times").And.Contain("declaration 0 (market)");
    }

    [Fact]
    public void Validate_ShouldRejectAPackageWithoutAPublisher_AndEverySourceNamingOne()
    {
        var package = Package([], [("olx_uz_website", "olx_uz")]);

        var error = ContentPackageCompositionRules.Validate([package]);

        Codes(error).Should().Equal("MissingPublisher", "ForeignPublisher");
        Fields(error)[0].Property.Should().Be("ContentPublishers");
        Fields(error)[0].Message.Should().Contain("declaration 0");
    }

    [Fact]
    public void Validate_ShouldRejectAPackageWithTwoPublishers_WhenEverySourceNamesOne()
    {
        var package = Package(["north", "south"], [("north_site", "north"), ("south_site", "south")]);

        var field = Fields(ContentPackageCompositionRules.Validate([package])).Should().ContainSingle().Which;

        field.Code.Should().Be("MultiplePublishers");
        field.Message.Should().Contain("declaration 0 (north, south)").And.Contain("not 2");
    }

    [Fact]
    public void Validate_ShouldRejectAPackageThatDeclaresOnePublisherTwice_WithoutAClaimAgainstItself()
    {
        var package = Package(["market", "market"], [("market_site", "market")]);

        Codes(ContentPackageCompositionRules.Validate([package])).Should().Equal("MultiplePublishers");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Validate_ShouldRejectASourceNamingAnotherPackagesPublisher(bool reversed)
    {
        var other = Package(["afisha"], [("afisha_website", "afisha"), ("afisha_extra", "olx_uz")]);

        var error = ContentPackageCompositionRules.Validate(Order(reversed, Olx, other));

        var field = Fields(error).Should().ContainSingle().Which;
        field.Code.Should().Be("ForeignPublisher");
        field.Property.Should().Be("ContentPublisherKey");
        field.Message.Should().Contain("afisha_extra").And.Contain("olx_uz").And.Contain(reversed ? "declaration 1 (olx_uz) declares it" : "declaration 0 (olx_uz) declares it");
    }

    [Fact]
    public void Validate_ShouldRejectASourceNamingAPublisherNobodyDeclares()
    {
        var package = Package(["afisha"], [("afisha_website", "ghost")]);

        var field = Fields(ContentPackageCompositionRules.Validate([package, Olx])).Should().ContainSingle().Which;

        field.Code.Should().Be("ForeignPublisher");
        field.Message.Should().Contain("afisha_website").And.Contain("ghost").And.NotContain("declares it");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Validate_ShouldRejectABindingToAnotherPackagesSource(bool reversed)
    {
        var other = Package(["afisha"], [("afisha_website", "afisha")], Binding<OlxLikeCategoryType>("olx_uz_website"));

        var error = ContentPackageCompositionRules.Validate(Order(reversed, Olx, other));

        var field = Fields(error).Should().ContainSingle().Which;
        field.Code.Should().Be("ForeignSource");
        field.Property.Should().Be("ContentSourceKey");
        field.Message.Should().Contain("olx_uz_website").And.Contain(nameof(OlxLikeCategoryType)).And.Contain("declares it");
    }

    [Fact]
    public void Validate_ShouldRejectABindingToASourceNobodyDeclares()
    {
        var package = Package(["afisha"], [("afisha_website", "afisha")], Binding<AfishaLikeCategoryType>("ghost_website"));

        var field = Fields(ContentPackageCompositionRules.Validate([package])).Should().ContainSingle().Which;

        field.Code.Should().Be("ForeignSource");
        field.Message.Should().Contain("ghost_website").And.NotContain("declares it");
    }

    [Fact]
    public void Validate_ShouldRejectASourceThatBindsTwoEnums_InsideOnePackage()
    {
        var package = Package(["market"], [("market_site", "market")],
            Binding<OlxLikeCategoryType>("market_site"), Binding<AfishaLikeCategoryType>("market_site"));

        var field = Fields(ContentPackageCompositionRules.Validate([package])).Should().ContainSingle().Which;

        field.Code.Should().Be("MultipleSourceEnums");
        field.Property.Should().Be("ExternalCategoryType");
        field.Message.Should().Contain("market_site").And.Contain(nameof(OlxLikeCategoryType)).And.Contain(nameof(AfishaLikeCategoryType));
    }

    [Theory]
    [InlineData(false, "MultipleSourceEnums", "ForeignSource")]
    [InlineData(true, "ForeignSource", "MultipleSourceEnums")]
    public void Validate_ShouldRejectASourceThatTwoPackagesBindToDifferentEnums_InDeclarationOrder(
        bool reversed,
        string first,
        string second)
    {
        var other = Package(["afisha"], [("afisha_website", "afisha")], Binding<AfishaLikeCategoryType>("olx_uz_website"));

        var error = ContentPackageCompositionRules.Validate(Order(reversed, Olx, other));

        Codes(error).Should().Equal(first, second);
    }

    [Fact]
    public void Validate_ShouldRejectAnEnumTwoSourcesBind_InsideOnePackage()
    {
        var package = Package(["market"], [("market_a", "market"), ("market_b", "market")],
            Binding<OlxLikeCategoryType>("market_a"), Binding<OlxLikeCategoryType>("market_b"));

        var field = Fields(ContentPackageCompositionRules.Validate([package])).Should().ContainSingle().Which;

        field.Code.Should().Be("SharedEnum");
        field.Property.Should().Be("ContentSourceKey");
        field.Message.Should().Contain(nameof(OlxLikeCategoryType)).And.Contain("market_a, market_b");
    }

    [Theory]
    [InlineData(false, "olx_uz_website, afisha_website")]
    [InlineData(true, "afisha_website, olx_uz_website")]
    public void Validate_ShouldRejectAnEnumTwoPackagesBind(bool reversed, string sources)
    {
        var other = Package(["afisha"], [("afisha_website", "afisha")], Binding<OlxLikeCategoryType>("afisha_website"));

        var error = ContentPackageCompositionRules.Validate(Order(reversed, Olx, other));

        var field = Fields(error).Should().ContainSingle().Which;
        field.Code.Should().Be("SharedEnum");
        field.Message.Should().Contain(nameof(OlxLikeCategoryType)).And.Contain(sources);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Validate_ShouldRejectAnEnumBoundTwiceWithTwoSetKeys(bool isAcrossPackages)
    {
        var again = Binding<OlxLikeCategoryType>("market_site") with { CategorySetKey = "other_categories" };
        ContentPackageDeclaration[] packages = isAcrossPackages
            ? [Package(["market"], [("market_site", "market")], Binding<OlxLikeCategoryType>("market_site")), Package(["afisha"], [("afisha_website", "afisha")], again)]
            : [Package(["market"], [("market_site", "market")], Binding<OlxLikeCategoryType>("market_site"), again, again)];

        var field = Fields(ContentPackageCompositionRules.Validate(packages)).Should().ContainSingle(error => error.Code != "ForeignSource").Which;

        field.Code.Should().Be("DuplicateKey");
        field.Property.Should().Be("CategorySetKey");
        field.Message.Should().Contain("market_site").And.Contain(nameof(OlxLikeCategoryType)).And.Contain("other_categories");
    }

    [Fact]
    public void Validate_ShouldReportEveryProblemInOnePass_InDeclarationOrder()
    {
        var withoutPublisher = Package([], [("x_site", "x")]);
        var twoPublishers = Package(["y", "z"], [("y_site", "y"), ("y_site", "z")]);
        var claimsAgain = Package(["y"], [("w_site", "y")],
            Binding<OlxLikeCategoryType>("w_site"), Binding<AfishaLikeCategoryType>("w_site"));

        var error = ContentPackageCompositionRules.Validate([withoutPublisher, twoPublishers, claimsAgain]);

        Codes(error).Should().Equal("MissingPublisher", "ForeignPublisher", "MultiplePublishers", "DuplicatePublisherKey",
            "DuplicateSourceKey", "MultipleSourceEnums");
        error!.Type.Should().Be(AppErrorType.Validation);
    }

    [Theory]
    [InlineData(nameof(ContentPackageDeclaration.ContentPublishers))]
    [InlineData(nameof(ContentPackageDeclaration.ContentSources))]
    [InlineData(nameof(ContentPackageDeclaration.CategoryBindings))]
    public void Validate_ShouldRejectANullEntry_NamingThePackageAndTheCollection(string collection)
    {
        var package = collection switch
        {
            nameof(ContentPackageDeclaration.ContentPublishers) => Afisha with { ContentPublishers = [.. Afisha.ContentPublishers, null!, null!] },
            nameof(ContentPackageDeclaration.ContentSources) => Afisha with { ContentSources = [null!, .. Afisha.ContentSources] },
            _ => Afisha with { CategoryBindings = [null!] },
        };

        var field = Fields(ContentPackageCompositionRules.Validate([Olx, package])).Should().ContainSingle().Which;

        field.Code.Should().Be("MissingItem");
        field.Property.Should().Be(collection);
        field.Message.Should().Contain("declaration 1 (afisha)").And.Contain(collection);
    }

    [Fact]
    public void Validate_ShouldRejectANullInput_AndANullDeclaration()
    {
        Assert.Throws<ArgumentNullException>(() => ContentPackageCompositionRules.Validate(null!));
        Assert.Throws<ArgumentException>(() => ContentPackageCompositionRules.Validate([Olx, null!]));
    }

    private static ContentPackageDeclaration OlxLike()
    {
        return Package(["olx_uz"], [("olx_uz_website", "olx_uz")],
            Binding<OlxLikeCategoryType>("olx_uz_website"));
    }

    private static ContentPackageDeclaration AfishaLike()
    {
        return Package(["afisha"], [("afisha_website", "afisha")]);
    }

    private static ContentPackageDeclaration Package(
        string[] publishers,
        (string Key, string Publisher)[] sources,
        params ContentSourceCategoryBinding[] bindings)
    {
        return SyncSamples.Package([.. publishers.Select(key => SyncSamples.Publisher(key))],
            [.. sources.Select(source => SyncSamples.Source(source.Key, source.Publisher))], bindings);
    }

    private static ContentSourceCategoryBinding Binding<TExternal>(string source) where TExternal : struct, Enum
    {
        return ContentSourceCategoryBinding.Of<TExternal>(new ContentSourceKey(source), "sample_categories");
    }

    private static ContentPackageDeclaration[] Order(bool reversed, params ContentPackageDeclaration[] declarations)
    {
        return reversed ? [.. Enumerable.Reverse(declarations)] : declarations;
    }

    private static IReadOnlyList<FieldError> Fields(ValidationError? error)
    {
        error.Should().NotBeNull();
        return error!.Failures;
    }

    private static IEnumerable<string> Codes(ValidationError? error)
    {
        return Fields(error).Select(field => field.Code);
    }

    private enum OlxLikeCategoryType
    {
        Cars = 1,
    }

    private enum AfishaLikeCategoryType
    {
        Concerts = 1,
    }
}
