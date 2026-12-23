using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;

namespace Scfd.Tests.Unit.Capabilities;

/// <summary>SCFD's wrapper over the Sources fetching layer: durable host repository, SCFD user agent.</summary>
public sealed class ScfdFetchingTests
{
    [Fact]
    public void AddScfdFetching_ShouldPlugThePostgresHostStore_AndIdentifyScfdByDefault()
    {
        var services = new ServiceCollection();
        services.AddScfdFetching();
        using var provider = services.BuildServiceProvider();

        services.Single(service => service.ServiceType == typeof(IFetchHostRepository)).ImplementationType.Should().Be<PostgresFetchHostRepository>();
        provider.GetRequiredService<IOptions<SourceFetchOptions>>().Value.UserAgent.Should().Be(ScfdFetchingServiceCollectionExtensions.DefaultUserAgent);
    }

    [Theory]
    [InlineData("Mozilla/5.0")]
    [InlineData("Mozilla/5.0 SCFD/0.1")]
    public void AddScfdFetching_ShouldRejectAnAnonymousUserAgent_AndAnImpoliteGap(string userAgent)
    {
        var services = new ServiceCollection();
        services.AddScfdFetching(options => { options.UserAgent = userAgent; options.MinimumDelay = TimeSpan.Zero; });
        using var provider = services.BuildServiceProvider();
        var read = () => provider.GetRequiredService<IOptions<SourceFetchOptions>>().Value;
        read.Should().Throw<OptionsValidationException>().Which.Failures.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("00:02:55", true)]
    [InlineData("00:10:00", false)]
    public void Configure_ShouldAcceptAFetchTimeout_OnlyWhenAStepRunsThatLong(string timeout, bool isAccepted)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name, EnvironmentName = "Development",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Scfd:Fetch:Timeout"] = timeout });
        builder.Configure();
        using var provider = builder.Services.BuildServiceProvider();
        var read = () => provider.GetRequiredService<IOptions<ScfdEngineOptions>>().Value;

        // The default lease is three minutes, and a step is cancelled five seconds before it ends.
        if (isAccepted)
            read.Should().NotThrow();
        else
            read.Should().Throw<OptionsValidationException>().WithMessage("*Scfd:Fetch:Timeout*");
    }
}
