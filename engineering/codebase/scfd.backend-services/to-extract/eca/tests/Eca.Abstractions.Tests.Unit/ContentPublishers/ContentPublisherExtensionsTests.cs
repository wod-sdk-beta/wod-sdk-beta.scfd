using System.Text;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Extensions;
using WoD.Sdk.Beta.Be.Files.Content;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Omd.Brands.Constants;
using WoD.Sdk.Beta.Be.Omd.Brands.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace Eca.Abstractions.Tests.Unit.ContentPublishers;

public sealed class ContentPublisherExtensionsTests
{
    private static readonly OrganizationSpec Organization = new() { Key = new OrganizationKey("acme"), Name = "Acme Corporation" };

    private static readonly BrandSpec Brand = new()
    {
        Key = "acme_brand",
        Name = "Acme",
        Description = new LocalizedText("The Acme brand.", new Dictionary<string, string> { ["ru"] = "Бренд Acme." }),
        Logo = new FileContentSpec { ContentType = BrandConstants.LogoContentType, Content = Encoding.UTF8.GetBytes("<svg/>") },
        OrganizationKey = Organization.Key,
    };

    [Fact]
    public void ToContentPublisherSpec_ShouldKeyThePublisherByTheOrganization_AndTakeTheBrandsFace()
    {
        var spec = Brand.ToContentPublisherSpec(Organization);

        spec.Key.Should().Be(Organization.Key);
        spec.Name.Should().Be(Brand.Name);
        spec.Description.Should().Be("The Acme brand.");
        spec.Logo.Should().BeSameAs(Brand.Logo);
    }

    [Fact]
    public void ToContentPublisherSpec_ShouldRefuse_ABrandOfAnotherOrganization()
    {
        var other = Brand with { OrganizationKey = new OrganizationKey("other") };

        FluentActions.Invoking(() => other.ToContentPublisherSpec(Organization)).Should().Throw<ArgumentException>().WithMessage("*acme_brand*other*acme*");
    }

    [Fact]
    public void ToContentPublisherSpec_ShouldRefuse_ANullBrandOrOrganization()
    {
        FluentActions.Invoking(() => ContentPublisherExtensions.ToContentPublisherSpec(null!, Organization)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => Brand.ToContentPublisherSpec(null!)).Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void BrandBounds_ShouldMatchThePublisherBounds_SoABrandAtItsLimitsStaysAValidPublisher()
    {
        BrandConstants.MaxNameLength.Should().Be(ContentPublisherConstants.MaxNameLength);
        BrandConstants.MaxDescriptionLength.Should().Be(ContentPublisherConstants.MaxDescriptionLength);
        BrandConstants.MaxLogoSizeBytes.Should().Be(ContentPublisherConstants.MaxLogoSizeBytes);
        BrandConstants.LogoContentType.Should().Be(ContentPublisherConstants.LogoContentType);
        BrandConstants.MaxKeyLength.Should().Be(OrganizationKey.MaxLength);
        BrandConstants.KeyPattern.Should().Be(OrganizationKey.Pattern);
    }
}
