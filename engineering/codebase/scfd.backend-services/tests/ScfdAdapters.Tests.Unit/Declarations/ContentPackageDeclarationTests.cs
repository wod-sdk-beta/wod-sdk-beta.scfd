using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentPackages;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Validators;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.DependencyInjection;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.DependencyInjection;

namespace ScfdAdapters.Tests.Unit.Declarations;

public sealed class ContentPackageDeclarationTests
{
    public static TheoryData<string, ContentPackageDeclaration> Packages => new()
    {
        { "OLX", OlxContentPackage.Declaration },
        { "Afisha", AfishaContentPackage.Declaration },
    };

    [Theory]
    [MemberData(nameof(Packages))]
    public void Declaration_ShouldPassTheCombinedChecks_Alone(string package, ContentPackageDeclaration declaration)
    {
        package.Should().NotBeEmpty();
        ContentPackageChecks.Valid([declaration]).Should().BeEmpty();
    }

    [Fact]
    public void Declarations_ShouldPassTheCombinedChecks_Together()
    {
        ContentPackageDeclaration[] both = [OlxContentPackage.Declaration, AfishaContentPackage.Declaration];

        ContentPackageChecks.Valid(both).Should().BeEmpty();
        ContentPackageChecks.KeysUnique(both).Should().BeEmpty();
        ContentPackageChecks.SourceAddressesUnique(both).Should().BeEmpty();
        ContentPackageChecks.ReferencesResolve(both).Should().BeEmpty();
        ContentPackageChecks.LogosValid(both).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Packages))]
    public void Declaration_ShouldPassTheCompositionRules_Alone(string package, ContentPackageDeclaration declaration)
    {
        package.Should().NotBeEmpty();
        ContentPackageCompositionRules.Validate([declaration]).Should().BeNull();
    }

    [Fact]
    public void Declarations_ShouldPassTheCompositionRules_TogetherInEitherOrder()
    {
        ContentPackageCompositionRules.Validate([OlxContentPackage.Declaration, AfishaContentPackage.Declaration]).Should().BeNull();
        ContentPackageCompositionRules.Validate([AfishaContentPackage.Declaration, OlxContentPackage.Declaration]).Should().BeNull();
    }

    [Fact]
    public void Declarations_ShouldPassTheCompositionRules_WhenEachPackageIsRegisteredTwice()
    {
        var services = new ServiceCollection().AddOlxContentPackage().AddAfishaContentPackage().AddOlxContentPackage().AddAfishaContentPackage();

        using var provider = services.BuildServiceProvider();

        ContentPackageCompositionRules.Validate(provider.GetServices<ContentPackageDeclaration>().ToArray()).Should().BeNull();
    }

    [Fact]
    public void Declarations_ShouldFailTheCombinedChecks_WhenOnePackageIsDeclaredTwice()
    {
        ContentPackageChecks.KeysUnique([OlxContentPackage.Declaration, OlxContentPackage.Declaration]).Should().HaveCount(4);
    }

    [Fact]
    public void Add_ShouldRegisterEachPackageOnce_AsASetAConsumerResolves()
    {
        var services = new ServiceCollection().AddOlxContentPackage().AddAfishaContentPackage().AddOlxContentPackage().AddAfishaContentPackage();

        using var provider = services.BuildServiceProvider();
        var declarations = provider.GetServices<ContentPackageDeclaration>().ToArray();

        declarations.Should().BeEquivalentTo([OlxContentPackage.Declaration, AfishaContentPackage.Declaration]);
        ContentPackageChecks.Valid(declarations).Should().BeEmpty();
    }
}
