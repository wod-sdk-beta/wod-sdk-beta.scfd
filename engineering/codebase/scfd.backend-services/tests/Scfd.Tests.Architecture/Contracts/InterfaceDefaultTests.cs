using System.Reflection;
using Scfd.Tests.Architecture.Naming;

namespace Scfd.Tests.Architecture.Contracts;

/// <summary>A new implementation of a public contract must not be weaker than the engine's without a word.</summary>
public sealed class InterfaceDefaultTests
{
    // Forgetting one of these loses a name, a check or a shortcut; pacing, destinations and model modes still hold.
    private static readonly string[] Harmless =
    [
        "ICaptureProcessor.CanServe(1)",
        "ICaptureProcessor.ValidateConfiguration(1)",
        "ICaptureProcessor.ValidateConfigurationAsync(2)",
        "ICaptureProcessor.get_Label(0)",
        "ICaptureProcessor.get_OperationKeys(0)",
        "ICaptureReader.MissingFields(1)",
        "IContentSourceConfigurationProvider.PostTimeZone(1)",
        "IContentSourceConfigurationProvider.ReadPostFilter(2)",
        "IDeliveryPostFilter.get_ShouldIgnoreTagOnlyUpdate(0)",
        "IFetchTransportFactory.AcquireAsync(4)",
        "IFetchTransportLease.get_CanStopBodyEarly(0)",
        "IFetchTransportLease.get_IsRobotsCachedByRoute(0)",
        "IStepBroker.get_OperationKeys(0)",
        "IStepBroker.get_ShouldResumeAfterRateLimit(0)",
    ];

    [Fact]
    public void PublicInterfaces_ShouldGiveADefault_OnlyWhereForgettingTheMemberIsHarmless()
    {
        var defaults = SolutionAssemblies.Read()
            .Where(assembly => assembly.GetName().Name!.StartsWith("WoD.Sdk.Beta.Be.Scfd.", StringComparison.Ordinal))
            .SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => type.IsInterface)
            .SelectMany(type => type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Where(method => method is { IsVirtual: true, IsAbstract: false })
                .Select(method => $"{type.Name}.{method.Name}({method.GetParameters().Length})"))
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.True(defaults.SequenceEqual(Harmless), "Default members of public interfaces:\n" + string.Join('\n', defaults));
    }
}
