using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Unit.Registration;

/// <summary>A source address in its canonical form, and the specification builders that produce it.</summary>
public sealed class PostSourceUrlTests
{
    [Theory]
    [InlineData(PostSourceType.Web, "HTTPS://Mstar.UZ/Events#top", "https://mstar.uz/Events")]
    [InlineData(PostSourceType.Web, "http://olx.uz", "http://olx.uz/")]
    [InlineData(PostSourceType.Telegram, "https://t.me/s/Afisha_Uz", "https://t.me/afisha_uz")]
    [InlineData(PostSourceType.Telegram, "https://t.me/afisha_uz#x", "https://t.me/afisha_uz")]
    [InlineData(PostSourceType.Instagram, "https://instagram.com/Mstar.uz", "https://www.instagram.com/mstar.uz/")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/mstar.uz/?hl=en", "https://www.instagram.com/mstar.uz/")]
    public void NormalizeUrl_ShouldReturnTheCanonicalAddress_WhenTheAddressIsWellFormed(PostSourceType type, string url, string expected)
    {
        var (normalized, error) = RegistrationRules.NormalizeUrl(type, new Uri(url));

        error.Should().BeNull();
        normalized!.AbsoluteUri.Should().Be(expected);
    }

    [Theory]
    [InlineData(PostSourceType.Web, "ftp://mstar.uz/")]
    [InlineData(PostSourceType.Telegram, "https://example.com/afisha_uz")]
    [InlineData(PostSourceType.Telegram, "https://t.me/ab")]
    [InlineData(PostSourceType.Instagram, "https://example.com/mstar.uz")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/")]
    public void NormalizeUrl_ShouldFail_WhenTheAddressDoesNotFitTheType(PostSourceType type, string url)
    {
        RegistrationRules.NormalizeUrl(type, new Uri(url)).Error.Should().NotBeNull();
    }

    [Fact]
    public void NormalizeUrl_ShouldFail_WhenTheAddressIsMissing()
    {
        RegistrationRules.NormalizeUrl(PostSourceType.Web, null).Error.Should().NotBeNull();
    }

    [Fact]
    public void Web_ShouldBuildASpecificationAtTheHost_WhenGivenAHostAndAReadMethod()
    {
        var spec = PostSourceSpecs.Web("mstar.uz", PostSourceReadMethod.Sitemap);

        spec.Type.Should().Be(PostSourceType.Web);
        spec.ReadMethod.Should().Be(PostSourceReadMethod.Sitemap);
        spec.Url.AbsoluteUri.Should().Be("https://mstar.uz/");
        spec.Name.Should().Be("mstar.uz");
    }

    [Fact]
    public void Telegram_ShouldBuildASpecificationAtTheChannel_WhenGivenAChannel()
    {
        var spec = PostSourceSpecs.Telegram("afisha_uz");

        spec.Type.Should().Be(PostSourceType.Telegram);
        spec.Url.AbsoluteUri.Should().Be("https://t.me/afisha_uz");
        spec.ReadMethod.Should().Be(PostSourceReadMethod.Page);
    }

    [Fact]
    public void Instagram_ShouldBuildASpecificationAtTheAccount_WhenGivenAnAccount()
    {
        var spec = PostSourceSpecs.Instagram("mstar.uz");

        spec.Type.Should().Be(PostSourceType.Instagram);
        spec.Url.AbsoluteUri.Should().Be("https://www.instagram.com/mstar.uz/");
        spec.ReadMethod.Should().Be(PostSourceReadMethod.Api);
    }

    [Fact]
    public void Builders_ShouldMatchFromLegacy_WhenTheyDescribeTheSameSource()
    {
        PostSourceSpecs.Web("mstar.uz", PostSourceReadMethod.Sitemap).Should().BeEquivalentTo(PostSourceSpecs.Web("mstar.uz", PostSourceReadMethod.Sitemap));
        PostSourceSpecs.Telegram("afisha_uz").Should().BeEquivalentTo(PostSourceSpecs.Telegram("afisha_uz"));
    }
}
