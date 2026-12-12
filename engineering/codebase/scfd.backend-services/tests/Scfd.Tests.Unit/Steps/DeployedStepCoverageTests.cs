using System.Reflection;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.Steps;

/// <summary>Fails when the deployed host registers an adapter or a processor no conformance case covers.</summary>
public sealed class DeployedStepCoverageTests(DeployedHost host) : IClassFixture<DeployedHost>
{
    /// <summary>Every registered adapter has a case; a new adapter in the host's composition needs one before it ships.</summary>
    [Fact]
    public void EveryRegisteredAdapter_ShouldHaveAConformanceCase()
    {
        HashSet<string> covered = [.. typeof(DeployedSourceAdapterConformanceTests).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(DeployedSourceAdapterConformanceTests).IsAssignableFrom(type))
            .SelectMany(type => type.GetCustomAttributes<CoversAdapterAttribute>())
            .Select(attribute => attribute.Key)];

        host.Adapters.Should().NotBeEmpty();
        host.Adapters.Select(adapter => adapter.Key).Where(key => !covered.Contains(key)).Should().BeEmpty(
            "each adapter the host registers needs a [CoversAdapter] case in DeployedSourceAdapterConformanceTests.cs");
    }

    /// <summary>Every registered processor is in the set the processor suite runs over, and the lookup returns it by its own key.</summary>
    [Fact]
    public void EveryRegisteredProcessor_ShouldBeInTheSuiteSetAndResolveByItsOwnKey()
    {
        var registered = host.Registrations.Where(descriptor => descriptor.ServiceType == typeof(ICaptureProcessor)).ToArray();

        registered.Should().NotBeEmpty();
        registered.Should().OnlyContain(descriptor => descriptor.IsKeyedService,
            "the engine looks a processor up by key, so a registration without one is never found");

        foreach (string key in registered.Select(descriptor => (string)descriptor.ServiceKey!))
        {
            host.Processors.Select(processor => processor.Key).Should().Contain(key, $"'{key}' is registered, so the suite must examine it");
            host.Services.GetKeyedService<ICaptureProcessor>(key)?.Key.Should().Be(key, $"the engine resolves '{key}' by that key");
        }
    }
}
