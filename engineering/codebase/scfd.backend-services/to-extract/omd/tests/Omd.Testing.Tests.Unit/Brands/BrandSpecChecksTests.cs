using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Omd.Brands.Constants;
using WoD.Sdk.Beta.Be.Omd.Brands.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Omd.Testing.Brands;

namespace Omd.Testing.Tests.Unit.Brands;

public sealed class BrandSpecChecksTests
{
    private static readonly BrandSpec Valid = new()
    {
        Key = "acme",
        Name = "Acme",
        Description = "The Acme brand.",
        Logo = new FileContentSpec { ContentType = BrandConstants.LogoContentType, Content = "<svg/>"u8.ToArray() },
        OrganizationKey = new OrganizationKey("acme"),
    };

    [Fact]
    public void SpecValid_ShouldPass_ASpecification()
    {
        BrandSpecChecks.SpecValid(Valid).Should().BeEmpty();
    }

    [Fact]
    public void SpecValid_ShouldFail_AMissingSpecification()
    {
        BrandSpecChecks.SpecValid(null!).Should().ContainSingle().Which.Should().Be("Supply a brand specification.");
    }

    [Theory]
    [InlineData("Acme")]
    [InlineData("acme\n")]
    [InlineData("")]
    [InlineData(null)]
    public void SpecValid_ShouldFail_ANoncanonicalKey(string? key)
    {
        BrandSpecChecks.SpecValid(Valid with { Key = key! }).Should().ContainSingle().Which.Should().StartWith("Key: ");
    }

    [Fact]
    public void SpecValid_ShouldAcceptAKeyAtTheLengthLimit_AndRejectOneOverIt()
    {
        BrandSpecChecks.SpecValid(Valid with { Key = new string('a', BrandConstants.MaxKeyLength) }).Should().BeEmpty();
        BrandSpecChecks.SpecValid(Valid with { Key = new string('a', BrandConstants.MaxKeyLength + 1) }).Should().ContainSingle();
    }

    [Fact]
    public void SpecValid_ShouldFail_ABadNameAndABadDescription()
    {
        BrandSpecChecks.SpecValid(Valid with { Name = " Acme" }).Should().ContainSingle().Which.Should().StartWith("Name: ");
        BrandSpecChecks.SpecValid(Valid with { Description = "" }).Should().ContainSingle().Which.Should().StartWith("Description: ");
        BrandSpecChecks.SpecValid(Valid with { Description = new string('a', BrandConstants.MaxDescriptionLength + 1) }).Should().ContainSingle();
    }

    [Fact]
    public void SpecValid_ShouldFail_ABadOrganizationKey()
    {
        BrandSpecChecks.SpecValid(Valid with { OrganizationKey = new OrganizationKey("Acme") }).Should().ContainSingle().Which.Should().StartWith("OrganizationKey: ");
    }

    [Fact]
    public void SpecValid_ShouldFail_ANullLogo_WithoutThrowing()
    {
        BrandSpecChecks.SpecValid(Valid with { Logo = null! }).Should().ContainSingle().Which.Should().Be("Logo: Supply the brand logo.");
    }

    [Fact]
    public void SpecValid_ShouldFail_ALogoOfTheWrongTypeOrSize()
    {
        BrandSpecChecks.SpecValid(Valid with { Logo = Valid.Logo with { ContentType = "image/png" } }).Should().ContainSingle().Which.Should().StartWith("Logo.ContentType: ");
        BrandSpecChecks.SpecValid(Valid with { Logo = Valid.Logo with { Content = ReadOnlyMemory<byte>.Empty } }).Should().ContainSingle().Which.Should().StartWith("Logo.Content: ");
        BrandSpecChecks.SpecValid(Valid with { Logo = Valid.Logo with { Content = new byte[BrandConstants.MaxLogoSizeBytes + 1] } }).Should().ContainSingle().Which.Should().StartWith("Logo.Content: ");
    }
}
