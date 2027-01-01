using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentSources;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Unit.Registration;

/// <summary>A source address is validated strictly and never rewritten: only a type's exact form passes.</summary>
public sealed class ContentSourceUrlTests
{
    [Theory]
    [InlineData(PlatformInstanceType.Other, "https://mstar.uz/")]
    [InlineData(PlatformInstanceType.Other, "http://olx.uz/")]
    [InlineData(PlatformInstanceType.Other, "https://www.mstar.uz/Events/Page?page=2")]
    [InlineData(PlatformInstanceType.Other, "https://mstar.uz:8443/events")]
    [InlineData(PlatformInstanceType.YouTube, "https://www.youtube.com/@wowtwo")]
    [InlineData(PlatformInstanceType.X, "https://x.com/wowtwo")]
    [InlineData(PlatformInstanceType.Facebook, "https://www.facebook.com/wowtwo.uz")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://www.whatsapp.com/channel/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PlatformInstanceType.Threads, "https://www.threads.com/@wowtwo")]
    [InlineData(PlatformInstanceType.TikTok, "https://www.tiktok.com/@wowtwo")]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/afisha_uz")]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/a1b2")]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/a1234567890123456789012345678901")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com/mstar.uz/")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com/teplostore_2022/")]
    public void Validate_ShouldAccept_WhenTheAddressIsInTheExactFormOfItsType(PlatformInstanceType type, string url)
    {
        ContentSourceSpecChecks.SpecValid(Spec(type, new Uri(url))).Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldRefuse_WhenTheAddressIsMissingOrRelative()
    {
        foreach (var type in new[] { PlatformInstanceType.Other, PlatformInstanceType.Telegram, PlatformInstanceType.Instagram })
        {
            AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(type, null!)));
            AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(type, new Uri("/events", UriKind.Relative))));
        }
    }

    [Theory]
    [InlineData(PlatformInstanceType.Other, "ftp://mstar.uz/")]
    [InlineData(PlatformInstanceType.Other, "mailto:desk@mstar.uz")]
    [InlineData(PlatformInstanceType.Telegram, "tg://resolve?domain=afisha_uz")]
    [InlineData(PlatformInstanceType.Instagram, "ftp://www.instagram.com/mstar.uz/")]
    public void Validate_ShouldRefuse_WhenTheAddressIsNotAbsoluteHttpOrHttps(PlatformInstanceType type, string url)
    {
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(type, new Uri(url))));
    }

    [Theory]
    [InlineData(PlatformInstanceType.Other, "https://mstar.uz/events#top")]
    [InlineData(PlatformInstanceType.Other, "https://mstar.uz/#")]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/afisha_uz#top")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com/mstar.uz/#top")]
    public void Validate_ShouldRefuse_WhenTheAddressHasAFragment(PlatformInstanceType type, string url)
    {
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(type, new Uri(url))));
    }

    [Theory]
    [InlineData(PlatformInstanceType.Other, "https://Mstar.UZ/")]
    [InlineData(PlatformInstanceType.Other, "HTTPS://mstar.uz/")]
    [InlineData(PlatformInstanceType.Other, "https://mstar.uz")]
    [InlineData(PlatformInstanceType.Other, "https://mstar.uz:443/")]
    [InlineData(PlatformInstanceType.Other, "http://mstar.uz:80/")]
    [InlineData(PlatformInstanceType.Other, "https://mstar.uz/events list")]
    [InlineData(PlatformInstanceType.Telegram, "https://T.me/afisha_uz")]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me:443/afisha_uz")]
    [InlineData(PlatformInstanceType.Instagram, "https://WWW.instagram.com/mstar.uz/")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com:443/mstar.uz/")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com/mstar uz/")]
    public void Validate_ShouldRefuse_WhenTheAddressIsNotItsOwnAbsoluteForm(PlatformInstanceType type, string url)
    {
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(type, new Uri(url))));
    }

    [Fact]
    public void Validate_ShouldRefuse_WhenTheAddressIsOverTheLengthLimitMeasuredOnTheOneString()
    {
        const string root = "https://mstar.uz/";
        var atLimit = new Uri(root.PadRight(ContentSourceConstants.MaxUrlLength, 'p'));

        ContentSourceSpecChecks.SpecValid(Spec(PlatformInstanceType.Other, atLimit)).Should().BeEmpty();
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(PlatformInstanceType.Other, new Uri(atLimit.AbsoluteUri + "p"))));
    }

    [Theory]
    [InlineData("https://t.me/s/afisha_uz")]
    [InlineData("https://t.me/Afisha_Uz")]
    [InlineData("https://t.me/afisha_uz/")]
    [InlineData("https://t.me/afisha_uz?before=10")]
    [InlineData("https://t.me/afisha_uz/101")]
    [InlineData("https://t.me/")]
    [InlineData("https://t.me/abc")]
    [InlineData("https://t.me/1afisha")]
    [InlineData("https://t.me/afisha-uz")]
    [InlineData("https://t.me/a12345678901234567890123456789012")]
    [InlineData("https://telegram.me/afisha_uz")]
    [InlineData("https://example.com/afisha_uz")]
    [InlineData("http://t.me/afisha_uz")]
    [InlineData("https://user@t.me/afisha_uz")]
    public void Validate_ShouldRefuse_WhenATelegramAddressIsNotExactlyAChannelOfTheHost(string url)
    {
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(PlatformInstanceType.Telegram, new Uri(url))));
    }

    [Theory]
    [InlineData("https://instagram.com/mstar.uz/")]
    [InlineData("https://www.instagram.com/Mstar.uz/")]
    [InlineData("https://www.instagram.com/mstar.uz")]
    [InlineData("https://www.instagram.com/mstar.uz/?hl=en")]
    [InlineData("https://www.instagram.com/mstar.uz/reels/")]
    [InlineData("https://www.instagram.com/")]
    [InlineData("https://www.instagram.com//")]
    [InlineData("https://m.instagram.com/mstar.uz/")]
    [InlineData("https://example.com/mstar.uz/")]
    [InlineData("http://www.instagram.com/mstar.uz/")]
    public void Validate_ShouldRefuse_WhenAnInstagramAddressIsNotExactlyAnAccountOfTheHost(string url)
    {
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(PlatformInstanceType.Instagram, new Uri(url))));
    }

    [Fact]
    public void Validate_ShouldTakeATelegramOrInstagramAddressOnlyFromItsOwnType()
    {
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(PlatformInstanceType.Telegram, new Uri("https://www.instagram.com/mstar.uz/"))));
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(PlatformInstanceType.Instagram, new Uri("https://t.me/afisha_uz"))));
        ContentSourceSpecChecks.SpecValid(Spec(PlatformInstanceType.Other, new Uri("https://t.me/afisha_uz"))).Should().BeEmpty();
    }

    [Fact]
    public void Web_ShouldBuildASpecificationAtTheHost_WhenGivenAHostAndAReadMethod()
    {
        var spec = ContentSourceSpecs.Web("mstar.uz", ContentSourceReadMethod.Sitemap);

        spec.PlatformInstanceType.Should().Be(PlatformInstanceType.Other);
        spec.ReadMethod.Should().Be(ContentSourceReadMethod.Sitemap);
        spec.Url.AbsoluteUri.Should().Be("https://mstar.uz/");
        spec.Name.Should().Be("mstar.uz");
        spec.Key.Should().Be(new ContentSourceKey("mstar_uz_source"));
        spec.ContentPublisherKey.Should().Be(new OrganizationKey("mstar_uz"));
    }

    [Fact]
    public void Telegram_ShouldBuildASpecificationAtTheChannel_WhenGivenAChannel()
    {
        var spec = ContentSourceSpecs.Telegram("afisha_uz");

        spec.PlatformInstanceType.Should().Be(PlatformInstanceType.Telegram);
        spec.Url.AbsoluteUri.Should().Be("https://t.me/afisha_uz");
        spec.ReadMethod.Should().Be(ContentSourceReadMethod.Page);
    }

    [Fact]
    public void Instagram_ShouldBuildASpecificationAtTheAccount_WhenGivenAnAccount()
    {
        var spec = ContentSourceSpecs.Instagram("mstar.uz");

        spec.PlatformInstanceType.Should().Be(PlatformInstanceType.Instagram);
        spec.Url.AbsoluteUri.Should().Be("https://www.instagram.com/mstar.uz/");
        spec.ReadMethod.Should().Be(ContentSourceReadMethod.Api);
    }

    [Fact]
    public void Builders_ShouldProduceSpecificationsTheValidatorAccepts()
    {
        ContentSourceSpecChecks.SpecValid(ContentSourceSpecs.Web("mstar.uz", ContentSourceReadMethod.Sitemap)).Should().BeEmpty();
        ContentSourceSpecChecks.SpecValid(ContentSourceSpecs.Telegram("afisha_uz")).Should().BeEmpty();
        ContentSourceSpecChecks.SpecValid(ContentSourceSpecs.Telegram("@afisha_uz")).Should().BeEmpty();
        ContentSourceSpecChecks.SpecValid(ContentSourceSpecs.Instagram("mstar.uz")).Should().BeEmpty();
    }

    [Theory]
    [InlineData(PlatformInstanceType.X, "WoWTwo", "https://x.com/wowtwo")]
    [InlineData(PlatformInstanceType.Facebook, "WoWTwo.uz", "https://www.facebook.com/wowtwo.uz")]
    [InlineData(PlatformInstanceType.WhatsApp, "0029VaAbCdEfGhIjKlMnOp", "https://www.whatsapp.com/channel/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PlatformInstanceType.YouTube, "@WoWTwo", "https://www.youtube.com/@wowtwo")]
    [InlineData(PlatformInstanceType.Threads, "@wowtwo", "https://www.threads.com/@wowtwo")]
    [InlineData(PlatformInstanceType.TikTok, "wowtwo", "https://www.tiktok.com/@wowtwo")]
    public void Platform_ShouldBuildASpecificationAtTheExactAddressTheValidatorAccepts_WhenGivenAHandle(
        PlatformInstanceType type,
        string handle,
        string url)
    {
        var spec = ContentSourceSpecs.Platform(type, handle);

        spec.PlatformInstanceType.Should().Be(type);
        spec.Url.AbsoluteUri.Should().Be(url);
        spec.ReadMethod.Should().Be(ContentSourceReadMethod.Page);
        ContentSourceSpecChecks.SpecValid(spec).Should().BeEmpty();
    }

    [Theory]
    [InlineData(PlatformInstanceType.Other)]
    [InlineData(PlatformInstanceType.Telegram)]
    [InlineData(PlatformInstanceType.Instagram)]
    public void Platform_ShouldRefuse_WhenTheTypeHasItsOwnBuilder(PlatformInstanceType type)
    {
        var build = () => ContentSourceSpecs.Platform(type, "wowtwo");

        build.Should().Throw<ArgumentException>();
    }

    private static ContentSourceSpec Spec(PlatformInstanceType type, Uri url)
    {
        return new()
        {
            Key = new ContentSourceKey("mstar_uz_source"),
            ContentPublisherKey = new OrganizationKey("mstar_uz"),
            Name = "Mstar",
            PlatformInstanceType = type,
            Url = url,
            ReadMethod = type == PlatformInstanceType.Instagram ? ContentSourceReadMethod.Api : ContentSourceReadMethod.Page,
        };
    }

    private static void AssertRefused(IReadOnlyList<string> failures)
    {
        failures.Should().ContainSingle().Which.Should().StartWith(nameof(ContentSourceSpec.Url) + ": ");
    }
}
