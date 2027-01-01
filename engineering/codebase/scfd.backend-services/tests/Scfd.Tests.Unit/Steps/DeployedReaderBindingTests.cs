using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Unit.Steps;

/// <summary>Checks which reader the deployed host binds to each source its packages declare.</summary>
public sealed class DeployedReaderBindingTests(DeployedHost host) : IClassFixture<DeployedHost>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EachDeclaredSource_ShouldHaveItsOwnReader_InWhateverOrderTheHostRegisters(bool isReversed)
    {
        SourceReaderBinding[] bindings = [.. host.Services.GetServices<SourceReaderBinding>()];
        var readers = new SourceReaders(isReversed ? bindings.Reverse() : bindings);

        Sources().ToDictionary(source => source.Key.Value, source => readers.Of(SourceReaderRules.ModelOf(source))?.Key).Should().BeEquivalentTo(
            new Dictionary<string, string?> { ["afisha_website"] = "afisha-uz", ["olx_uz_website"] = "olx_uz_website" });
    }

    [Fact]
    public void TheGenericReaders_ShouldBeRegisteredAndServeNoSource()
    {
        host.Adapters.Select(adapter => adapter.Key).Should().Contain(["generic-page", "generic-site", "generic-feed"]);
        host.Services.GetServices<SourceReaderBinding>().Should().OnlyContain(binding => binding.ReadMethod == null);
        var website = SourceReaderRules.ModelOf(Sources().First()) with { Key = "other_website", ReadMethod = ContentSourceReadMethod.Page };

        host.Services.GetRequiredService<SourceReaders>().Of(website).Should().BeNull();
    }

    [Fact]
    public void TheDeployedBindings_ShouldPassTheStartRules()
    {
        SourceReaderRules.Validate(host.Services.GetRequiredService<SourceReaders>(), host.Brokers, Packages()).Should().BeNull();
    }

    private ContentPackageDeclaration[] Packages()
    {
        return [.. host.Services.GetServices<ContentPackageDeclaration>()];
    }

    private IEnumerable<ContentSourceSpec> Sources()
    {
        return Packages().SelectMany(package => package.ContentSources).DistinctBy(source => source.Key);
    }
}
