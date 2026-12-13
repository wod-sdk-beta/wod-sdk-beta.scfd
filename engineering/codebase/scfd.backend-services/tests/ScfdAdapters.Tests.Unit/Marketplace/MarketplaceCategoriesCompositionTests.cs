using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Sources.Olx.Constants;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;

namespace ScfdAdapters.Tests.Unit.Marketplace;

/// <summary>The marketplace composition maps OLX's category entity, and does so once however often it runs.</summary>
public sealed class MarketplaceCategoriesCompositionTests
{
    [Fact]
    public void AddScfdListingPostSources_ShouldRegisterOlxsCategoryContribution()
    {
        var services = new ServiceCollection();

        services.AddScfdListingPostSources();

        services.Where(descriptor => descriptor.ServiceType == typeof(IScfdModelContribution))
            .Select(descriptor => ((IScfdModelContribution)descriptor.ImplementationInstance!).Key)
            .Should().Equal(OlxConstants.SourceKey);
    }

    [Fact]
    public void AddScfdListingPostSources_ShouldRegisterItOnce_WhenTheCompositionRunsTwice()
    {
        var services = new ServiceCollection();

        services.AddScfdListingPostSources();
        services.AddScfdListingPostSources();

        services.Count(descriptor => descriptor.ServiceType == typeof(IScfdModelContribution)).Should().Be(1);
    }
}
