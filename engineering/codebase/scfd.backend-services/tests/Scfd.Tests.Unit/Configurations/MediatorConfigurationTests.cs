using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Scfd.Api.Configurations;
using WoD.Sdk.Beta.Be.Mediator;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.ScfdAdapters.Integrations;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;
using SharedHost = WoD.Sdk.Beta.Be.Scfd.Hosting.Configurations.HostConfiguration;

namespace Scfd.Tests.Unit.Configurations;

/// <summary>Whether the mediator turns an exception into a result is each host's own choice.</summary>
public sealed class MediatorConfigurationTests
{
    [Theory]
    [InlineData("internal", false)]
    [InlineData("public", true)]
    public void Configure_ShouldTurnExceptionMappingOff_OnlyForTheHostThatServesSources(string audience, bool expected)
    {
        var builder = Builder(audience);

        builder.Configure();

        Read(builder).Should().Be(expected);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Registrations_ShouldKeepTheValueOfAnotherProductsHost(bool value)
    {
        var builder = Builder("internal");
        builder.Services.Configure<MediatorOptions>(options => options.ExceptionToResult = value);

        SharedHost.Configure(builder);
        builder.Services.AddOcharoEventContentSources();
        builder.Services.AddScfdListingContentSources();
        builder.Services.AddScfdIntegrations();
        builder.Services.AddScfdInstagram();

        Read(builder).Should().Be(value, "no SCFD package chooses it for a host");
    }

    private static WebApplicationBuilder Builder(string audience)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name, EnvironmentName = "Development",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DB_CONNECTION"] = "Host=127.0.0.1;Port=1;Database=unreachable;Username=synthetic", ["Scfd:Sources:Audience"] = audience,
        });

        return builder;
    }

    private static bool Read(WebApplicationBuilder builder)
    {
        using var provider = builder.Services.BuildServiceProvider();

        return provider.GetRequiredService<IOptions<MediatorOptions>>().Value.ExceptionToResult;
    }
}
