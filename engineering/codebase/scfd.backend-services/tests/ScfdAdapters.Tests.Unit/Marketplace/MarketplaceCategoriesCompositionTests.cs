using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace ScfdAdapters.Tests.Unit.Marketplace;

/// <summary>The marketplace composition maps OLX's category entity, and does so once however often it runs.</summary>
public sealed class MarketplaceCategoriesCompositionTests
{
    [Fact]
    public void AddScfdListingContentSources_ShouldRegisterOlxsCategoryContribution()
    {
        var services = new ServiceCollection();

        services.AddScfdListingContentSources();

        var contribution = Contributions(services).Should().ContainSingle().Which;
        contribution.Key.Should().Be(OlxConstants.SourceKey);
        contribution.ExternalType.Should().Be(typeof(OlxExternalCategoryType));
    }

    [Fact]
    public void AddScfdListingContentSources_ShouldRegisterItOnce_WhenTheCompositionRunsTwice()
    {
        var services = new ServiceCollection();

        services.AddScfdListingContentSources();
        services.AddScfdListingContentSources();

        Contributions(services).Should().ContainSingle();
    }

    private static IScfdModelContribution[] Contributions(IServiceCollection services)
    {
        using var provider = services.BuildServiceProvider();
        var packages = provider.GetServices<ContentPackageDeclaration>();
        return [.. provider.GetServices<IScfdModelContribution>(), .. ScfdModelContributions.FromBindings(packages)];
    }
}
