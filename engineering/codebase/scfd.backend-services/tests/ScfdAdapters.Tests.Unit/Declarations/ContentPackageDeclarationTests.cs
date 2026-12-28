using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentPackages;
using WoD.Sdk.Beta.Be.Scfd.Module.ContentPackages.Validators;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Declarations;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.DependencyInjection;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.Declarations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Afisha.DependencyInjection;

namespace ScfdAdapters.Tests.Unit.Declarations;

/// <summary>Checks every package the deployed host registers, so a new one is covered without an edit here.</summary>
public sealed class ContentPackageDeclarationTests
{
    private static readonly ContentPackageDeclaration[] Registered = RegisteredByTheHost();

    /// <summary>Gets each registered declaration under its publisher's key.</summary>
    public static TheoryData<string, ContentPackageDeclaration> Packages
    {
        get
        {
            var packages = new TheoryData<string, ContentPackageDeclaration>();
            foreach (var declaration in Registered)
                packages.Add(string.Join(", ", declaration.ContentPublishers.Select(spec => spec.Key.Value)), declaration);
            return packages;
        }
    }

    [Fact]
    public void Host_ShouldRegisterEachPackageOnce_TheActiveOnesAmongThem()
    {
        Registered.Should().OnlyHaveUniqueItems()
            .And.Contain([OlxContentPackage.Declaration, AfishaContentPackage.Declaration]);
    }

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
        ContentPackageChecks.Valid(Registered).Should().BeEmpty();
        ContentPackageChecks.KeysUnique(Registered).Should().BeEmpty();
        ContentPackageChecks.SourceAddressesUnique(Registered).Should().BeEmpty();
        ContentPackageChecks.ReferencesResolve(Registered).Should().BeEmpty();
        ContentPackageChecks.LogosValid(Registered).Should().BeEmpty();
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
        ContentPackageCompositionRules.Validate(Registered).Should().BeNull();
        ContentPackageCompositionRules.Validate([.. Registered.Reverse()]).Should().BeNull();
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

    // Composes the internal audience's services and starts none of them.
    private static ContentPackageDeclaration[] RegisteredByTheHost()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["Scfd:Sources:Audience"] = "internal";
        builder.Configure();
        using var provider = builder.Services.BuildServiceProvider();

        return [.. provider.GetServices<ContentPackageDeclaration>()];
    }
}
