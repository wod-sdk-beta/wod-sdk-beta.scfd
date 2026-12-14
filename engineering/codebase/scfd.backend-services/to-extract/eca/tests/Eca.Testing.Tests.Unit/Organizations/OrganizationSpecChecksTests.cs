using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.Testing.Organizations;
using WoD.Sdk.Beta.Be.Omd.Organizations.Constants;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace Eca.Testing.Tests.Unit.Organizations;

public sealed class OrganizationSpecChecksTests
{
    private static readonly OrganizationSpec Valid = new() { Key = new OrganizationKey("acme"), Name = "Acme" };

    [Fact]
    public void SpecValid_ShouldPass_ASpecification()
    {
        OrganizationSpecChecks.SpecValid(Valid).Should().BeEmpty();
    }

    [Fact]
    public void SpecValid_ShouldFail_AMissingSpecification()
    {
        OrganizationSpecChecks.SpecValid(null!).Should().ContainSingle().Which.Should().Be("Supply an organization specification.");
    }

    [Theory]
    [InlineData("Acme")]
    [InlineData("acme\n")]
    [InlineData("")]
    public void SpecValid_ShouldFail_ANoncanonicalKey(string key)
    {
        OrganizationSpecChecks.SpecValid(Valid with { Key = new OrganizationKey(key) }).Should().ContainSingle().Which.Should().StartWith("Key: ");
    }

    [Fact]
    public void SpecValid_ShouldFail_AnUnsetKey()
    {
        OrganizationSpecChecks.SpecValid(Valid with { Key = default }).Should().ContainSingle().Which.Should().StartWith("Key: ");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" Acme")]
    public void SpecValid_ShouldFail_ABadName(string name)
    {
        OrganizationSpecChecks.SpecValid(Valid with { Name = name }).Should().ContainSingle().Which.Should().StartWith("Name: ");
    }

    [Fact]
    public void SpecValid_ShouldAcceptANameAtTheLimit_AndRejectOneOverIt()
    {
        OrganizationSpecChecks.SpecValid(Valid with { Name = new string('a', OrganizationConstants.MaxNameLength) }).Should().BeEmpty();
        OrganizationSpecChecks.SpecValid(Valid with { Name = new string('a', OrganizationConstants.MaxNameLength + 1) }).Should().ContainSingle();
    }
}
