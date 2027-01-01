using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSourceCategories.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentPackages;
using WoD.Sdk.Beta.Be.Foundation.Enums;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace Eca.Testing.Tests.Unit.ContentPackages;

public sealed class ContentPackageChecksTests
{
    private static readonly ContentPackageDeclaration Alpha = SampleDeclarations.Package("alpha");
    private static readonly ContentPackageDeclaration Beta = SampleDeclarations.Package("beta");

    [Fact]
    public void Valid_ShouldPass_TwoPackagesDeclaredTogether()
    {
        ContentPackageChecks.Valid([Alpha, Beta]).Should().BeEmpty();
    }

    [Fact]
    public void Valid_ShouldPass_AnEmptySet()
    {
        ContentPackageChecks.Valid([]).Should().BeEmpty();
    }

    [Fact]
    public void Valid_ShouldReportEveryKindOfFailure()
    {
        var broken = Alpha with
        {
            Organizations = [Alpha.Organizations[0] with { Name = " padded" }],
            ContentSources = [.. Alpha.ContentSources, SampleDeclarations.Source("gamma", "missing")],
        };

        var failures = ContentPackageChecks.Valid([broken, Alpha]);

        failures.Should().Contain(failure => failure.StartsWith("alpha: Name: ", StringComparison.Ordinal))
            .And.Contain(failure => failure.Contains("Declare organization key alpha once", StringComparison.Ordinal))
            .And.Contain(failure => failure.Contains("Declare content publisher missing", StringComparison.Ordinal));
    }

    [Fact]
    public void Checks_ShouldRejectANullSet_AndANullPackage()
    {
        FluentActions.Invoking(() => ContentPackageChecks.Valid(null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => ContentPackageChecks.Valid([Alpha, null!])).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void SpecsValid_ShouldFail_AnOrganizationWithABadKey()
    {
        var broken = Alpha with { Organizations = [Alpha.Organizations[0] with { Key = new OrganizationKey("Alpha") }] };

        ContentPackageChecks.SpecsValid([broken]).Should().ContainSingle().Which.Should().StartWith("Alpha: Key: ");
    }

    [Fact]
    public void SpecsValid_ShouldFail_ABrandWithAnEmptyName()
    {
        var broken = Alpha with { Brands = [Alpha.Brands[0] with { Name = "" }] };

        ContentPackageChecks.SpecsValid([broken]).Should().ContainSingle().Which.Should().StartWith("alpha: Name: ");
    }

    [Fact]
    public void SpecsValid_ShouldFail_APublisherWithAWrongLogoType()
    {
        var logo = Alpha.ContentPublishers[0].Logo with { ContentType = "image/png" };
        var broken = Alpha with { ContentPublishers = [Alpha.ContentPublishers[0] with { Logo = logo }] };

        ContentPackageChecks.SpecsValid([broken]).Should().ContainSingle().Which.Should().StartWith("alpha: Logo.ContentType: ");
    }

    [Fact]
    public void SpecsValid_ShouldFail_ASourceWithABadUrl()
    {
        var broken = Alpha with { ContentSources = [Alpha.ContentSources[0] with { Url = new Uri("http://www.alpha.example") }] };

        ContentPackageChecks.SpecsValid([broken]).Should().ContainSingle().Which.Should().StartWith("alpha_website: Url: ");
    }

    [Fact]
    public void SpecsValid_ShouldFail_ANullSpecification()
    {
        var broken = Alpha with { Brands = [null!] };

        ContentPackageChecks.SpecsValid([broken]).Should().ContainSingle().Which.Should().Contain("Supply a brand specification.");
    }

    [Fact]
    public void KeysUnique_ShouldFail_OnePackageRegisteredTwice_OncePerKind()
    {
        var failures = ContentPackageChecks.KeysUnique([Alpha, Alpha]);

        failures.Should().HaveCount(4).And.OnlyContain(failure => failure.Contains("once, not 2 times", StringComparison.Ordinal));
        failures.Should().Contain(failure => failure.Contains("organization key alpha", StringComparison.Ordinal))
            .And.Contain(failure => failure.Contains("brand key alpha", StringComparison.Ordinal))
            .And.Contain(failure => failure.Contains("content publisher key alpha", StringComparison.Ordinal))
            .And.Contain(failure => failure.Contains("content source key alpha_website", StringComparison.Ordinal));
    }

    [Fact]
    public void KeysUnique_ShouldFail_ASourceKeyTwoPackagesShare()
    {
        var other = Beta with { ContentSources = [Beta.ContentSources[0] with { Key = Alpha.ContentSources[0].Key }] };

        ContentPackageChecks.KeysUnique([Alpha, other]).Should().ContainSingle().Which.Should().Contain("content source key alpha_website");
    }

    [Fact]
    public void KeysUnique_ShouldAllow_AnOrganizationAndItsPublisherToShareAKey()
    {
        ContentPackageChecks.KeysUnique([Alpha, Beta]).Should().BeEmpty();
    }

    [Fact]
    public void SourceAddressesUnique_ShouldFail_TwoSourcesThatReadOneAddress()
    {
        var twin = Beta with { ContentSources = [Beta.ContentSources[0] with { Url = Alpha.ContentSources[0].Url }] };

        var failures = ContentPackageChecks.SourceAddressesUnique([Alpha, twin]);

        failures.Should().ContainSingle().Which.Should().StartWith("alpha_website: Url: ").And.Contain("beta_website").And.Contain("https://www.alpha.example/");
    }

    [Fact]
    public void SourceAddressesUnique_ShouldAllow_OneUrlOnTwoPlatforms()
    {
        var other = Beta with { ContentSources = [Beta.ContentSources[0] with { Url = Alpha.ContentSources[0].Url, PlatformInstanceType = PlatformInstanceType.Telegram }] };

        ContentPackageChecks.SourceAddressesUnique([Alpha, other]).Should().BeEmpty();
    }

    [Fact]
    public void ReferencesResolve_ShouldFail_ASourceWhoseContentPublisherIsNotDeclared()
    {
        var broken = Alpha with { ContentSources = [Alpha.ContentSources[0] with { ContentPublisherKey = new OrganizationKey("ghost") }] };

        ContentPackageChecks.ReferencesResolve([broken]).Should().ContainSingle().Which.Should().Be("alpha_website: ContentPublisherKey: Declare content publisher ghost for the source.");
    }

    [Fact]
    public void ReferencesResolve_ShouldFail_APublisherWhoseOrganizationIsNotDeclared()
    {
        var broken = Alpha with { Organizations = [] };

        ContentPackageChecks.ReferencesResolve([broken]).Should().Contain("alpha: Key: Declare organization alpha for the publisher.");
    }

    [Fact]
    public void ReferencesResolve_ShouldFail_ABrandWhoseOrganizationIsNotDeclared()
    {
        var broken = Alpha with { Brands = [Alpha.Brands[0] with { OrganizationKey = new OrganizationKey("ghost") }] };

        ContentPackageChecks.ReferencesResolve([broken]).Should().ContainSingle().Which.Should().Be("alpha: OrganizationKey: Declare organization ghost for the brand.");
    }

    [Fact]
    public void ReferencesResolve_ShouldResolve_AReferenceAcrossPackages()
    {
        var sourceOnly = Beta with { Organizations = [], Brands = [], ContentPublishers = [], ContentSources = [SampleDeclarations.Source("beta", "alpha")] };

        ContentPackageChecks.ReferencesResolve([Alpha, sourceOnly]).Should().BeEmpty();
        ContentPackageChecks.ReferencesResolve([sourceOnly]).Should().ContainSingle();
    }

    [Fact]
    public void LogosValid_ShouldFail_ABrandLogoThatIsNotXml()
    {
        var broken = Alpha with { Brands = [Alpha.Brands[0] with { Logo = SampleDeclarations.Logo("not an svg") }] };

        ContentPackageChecks.LogosValid([broken]).Should().ContainSingle().Which.Should().StartWith("alpha: Logo: Supply the logo as a well-formed SVG document");
    }

    [Fact]
    public void LogosValid_ShouldFail_APublisherLogoWithAScript()
    {
        var script = SampleDeclarations.Svg.Replace("<path", "<script>alert(1)</script><path", StringComparison.Ordinal);
        var broken = Alpha with { ContentPublishers = [Alpha.ContentPublishers[0] with { Logo = SampleDeclarations.Logo(script) }] };

        ContentPackageChecks.LogosValid([broken]).Should().ContainSingle().Which.Should().StartWith("alpha: Logo: Supply the logo without a script");
    }

    [Fact]
    public void CategoryBindingsUnique_ShouldPass_OneEnumPerSourceAndOneSourcePerEnum()
    {
        var first = Bound(Alpha, Binding<SampleExternalCategoryType>("alpha_website"));
        var second = Bound(Beta, Binding<OtherExternalCategoryType>("beta_website"));

        ContentPackageChecks.CategoryBindingsUnique([first, second]).Should().BeEmpty();
        ContentPackageChecks.Valid([first, second]).Should().BeEmpty();
    }

    [Fact]
    public void CategoryBindingsUnique_ShouldPass_AnIdenticalBindingRepeated_WithinAndAcrossPackages()
    {
        var repeated = Bound(Alpha, Binding<SampleExternalCategoryType>("alpha_website"), Binding<SampleExternalCategoryType>("alpha_website"));
        var again = Bound(Beta, Binding<SampleExternalCategoryType>("alpha_website"));

        ContentPackageChecks.CategoryBindingsUnique([repeated]).Should().BeEmpty();
        ContentPackageChecks.CategoryBindingsUnique([repeated, again]).Should().BeEmpty();
        ContentPackageChecks.CategoryBindingsUnique([again, repeated]).Should().BeEmpty();
        ContentPackageChecks.Valid([repeated]).Should().BeEmpty();
    }

    [Fact]
    public void CategoryBindingsUnique_ShouldFail_AnEnumBoundTwiceWithTwoSetKeys()
    {
        var again = Binding<SampleExternalCategoryType>("alpha_website") with { CategorySetKey = "other_categories" };
        var broken = Bound(Alpha, Binding<SampleExternalCategoryType>("alpha_website"), again, again);

        var failures = ContentPackageChecks.CategoryBindingsUnique([broken]);

        failures.Should().ContainSingle().Which.Should().StartWith("alpha_website: CategorySetKey: Give content source alpha_website one category set key")
            .And.Contain("other_categories");
        ContentPackageChecks.Valid([broken]).Should().BeEquivalentTo(failures);
    }

    [Fact]
    public void CategoryBindingsUnique_ShouldFail_ASourceThatBindsTwoEnums_WithinOnePackage()
    {
        var broken = Bound(Alpha, Binding<SampleExternalCategoryType>("alpha_website"), Binding<OtherExternalCategoryType>("alpha_website"));

        var failures = ContentPackageChecks.CategoryBindingsUnique([broken]);

        failures.Should().ContainSingle().Which.Should().StartWith("alpha_website: ExternalCategoryType: Bind one enum to content source alpha_website")
            .And.Contain(nameof(SampleExternalCategoryType)).And.Contain(nameof(OtherExternalCategoryType));
        ContentPackageChecks.Valid([broken]).Should().BeEquivalentTo(failures);
    }

    [Fact]
    public void CategoryBindingsUnique_ShouldFail_ASourceThatBindsTwoEnums_AcrossPackages_InBothOrders()
    {
        var first = Bound(Alpha, Binding<SampleExternalCategoryType>("alpha_website"));
        var second = Bound(Beta, Binding<OtherExternalCategoryType>("alpha_website"));

        foreach (var set in new[] { new[] { first, second }, new[] { second, first } })
        {
            var failures = ContentPackageChecks.CategoryBindingsUnique(set);

            failures.Should().ContainSingle().Which.Should().StartWith("alpha_website: ExternalCategoryType: ")
                .And.Contain(nameof(SampleExternalCategoryType)).And.Contain(nameof(OtherExternalCategoryType));
            ContentPackageChecks.Valid(set).Should().BeEquivalentTo(failures);
        }
    }

    [Fact]
    public void CategoryBindingsUnique_ShouldFail_AnEnumBoundToTwoSources_WithinOnePackage()
    {
        var broken = Bound(Alpha, Binding<SampleExternalCategoryType>("alpha_website"), Binding<SampleExternalCategoryType>("other_website"));

        ContentPackageChecks.CategoryBindingsUnique([broken]).Should().ContainSingle().Which.Should()
            .StartWith("alpha_website: ContentSourceKey: Bind enum ").And.Contain(nameof(SampleExternalCategoryType)).And.EndWith("not alpha_website, other_website.");
    }

    [Fact]
    public void CategoryBindingsUnique_ShouldFail_AnEnumBoundToTwoSources_AcrossPackages_InBothOrders()
    {
        var first = Bound(Alpha, Binding<SampleExternalCategoryType>("alpha_website"));
        var second = Bound(Beta, Binding<SampleExternalCategoryType>("beta_website"));

        ContentPackageChecks.CategoryBindingsUnique([first, second]).Should().ContainSingle().Which.Should()
            .StartWith("alpha_website: ContentSourceKey: ").And.EndWith("not alpha_website, beta_website.");
        ContentPackageChecks.CategoryBindingsUnique([second, first]).Should().ContainSingle().Which.Should()
            .StartWith("beta_website: ContentSourceKey: ").And.EndWith("not beta_website, alpha_website.");
        ContentPackageChecks.Valid([first, second]).Should().ContainSingle().Which.Should().Contain("Bind enum ");
        ContentPackageChecks.Valid([second, first]).Should().ContainSingle().Which.Should().Contain("Bind enum ");
    }

    [Fact]
    public void CategoryBindingsUnique_ShouldReportEachConflict_InOnePass()
    {
        var broken = Bound(Alpha, Binding<SampleExternalCategoryType>("alpha_website"), Binding<OtherExternalCategoryType>("alpha_website"),
            Binding<SampleExternalCategoryType>("other_website"));

        ContentPackageChecks.CategoryBindingsUnique([broken]).Should().HaveCount(2);
    }

    [Fact]
    public void CategoryBindingsUnique_ShouldIgnore_ANullBinding_AndAMissingBindingList()
    {
        var withNull = Alpha with { CategoryBindings = [null!, Binding<SampleExternalCategoryType>("alpha_website")] };
        var withoutList = Beta with { CategoryBindings = null! };

        ContentPackageChecks.CategoryBindingsUnique([withNull, withoutList]).Should().BeEmpty();
    }

    [Fact]
    public void CategoryBindingsResolve_ShouldStillResolve_ABindingToAnotherPackagesSource()
    {
        var foreign = Bound(Beta, Binding<SampleExternalCategoryType>("alpha_website"));

        ContentPackageChecks.CategoryBindingsResolve([Alpha, foreign]).Should().BeEmpty();
    }

    [Fact]
    public void LogosValid_ShouldLeaveAnEmptyLogoToItsSpecCheck()
    {
        var broken = Alpha with { Brands = [Alpha.Brands[0] with { Logo = SampleDeclarations.Logo("") }] };

        ContentPackageChecks.LogosValid([broken]).Should().BeEmpty();
        ContentPackageChecks.SpecsValid([broken]).Should().ContainSingle().Which.Should().StartWith("alpha: Logo.Content: ");
    }

    private static ContentPackageDeclaration Bound(ContentPackageDeclaration package, params ContentSourceCategoryBinding[] bindings)
    {
        return package with { CategoryBindings = bindings };
    }

    private static ContentSourceCategoryBinding Binding<TExternal>(string source) where TExternal : struct, Enum
    {
        return ContentSourceCategoryBinding.Of<TExternal>(new ContentSourceKey(source), "sample_categories");
    }

    [EnumRoutePattern(ContentSourceCategoryConstants.RoutePattern)]
    private enum OtherExternalCategoryType
    {
        [EnumRoute("/pets/")]
        Pets,
    }
}
