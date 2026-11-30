using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Capabilities;

namespace Scfd.Tests.Unit.Capabilities;

/// <summary>SCFD's wrapper over the Sources fetching layer: the durable host store and a user agent that names Harvest.</summary>
public sealed class ScfdFetchingTests
{
    [Fact]
    public void AddScfdFetching_ShouldPlugThePostgresHostStore_AndIdentifyHarvestByDefault()
    {
        var services = new ServiceCollection();
        services.AddScfdFetching();
        using var provider = services.BuildServiceProvider();

        services.Single(service => service.ServiceType == typeof(IFetchHostStore)).ImplementationType.Should().Be<PostgresHostFetchStore>();
        provider.GetRequiredService<IOptions<SourceFetchOptions>>().Value.UserAgent.Should().Be(ScfdFetchingServiceCollectionExtensions.DefaultUserAgent);
    }

    [Theory]
    [InlineData("Mozilla/5.0")]
    [InlineData("Mozilla/5.0 Harvest/0.1")]
    public void AddScfdFetching_ShouldRejectAnAnonymousUserAgent_AndAnImpoliteGap(string userAgent)
    {
        var services = new ServiceCollection();
        services.AddScfdFetching(options => { options.UserAgent = userAgent; options.MinimumDelay = TimeSpan.Zero; });
        using var provider = services.BuildServiceProvider();
        var read = () => provider.GetRequiredService<IOptions<SourceFetchOptions>>().Value;
        read.Should().Throw<OptionsValidationException>().Which.Failures.Should().HaveCount(2);
    }
}
