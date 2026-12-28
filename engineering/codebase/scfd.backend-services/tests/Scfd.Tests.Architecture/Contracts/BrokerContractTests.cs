using System.Reflection;

namespace Scfd.Tests.Architecture.Contracts;

/// <summary>A broker of the public contract works in process too; one only the HTTP client serves stays there.</summary>
public sealed class BrokerContractTests
{
    [Fact]
    public void BrokerContracts_ShouldHaveAModuleImplementation()
    {
        var module = Assembly.Load("WoD.Sdk.Beta.Be.Scfd.Module").GetTypes().Where(type => type is { IsClass: true, IsAbstract: false }).ToList();

        var unserved = Assembly.Load("WoD.Sdk.Beta.Be.Scfd.Abstractions").GetExportedTypes()
            .Where(type => type.IsInterface && type.Name.EndsWith("Broker", StringComparison.Ordinal))
            .Where(contract => !module.Any(contract.IsAssignableFrom))
            .Select(contract => contract.Name)
            .ToList();

        Assert.Empty(unserved);
    }
}
