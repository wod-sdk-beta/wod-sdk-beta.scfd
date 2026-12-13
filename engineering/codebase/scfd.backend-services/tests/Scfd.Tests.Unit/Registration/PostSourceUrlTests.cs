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
public sealed class PostSourceUrlTests
{
    [Theory]
    [InlineData(PostSourceType.Web, "https://mstar.uz/")]
    [InlineData(PostSourceType.Web, "http://olx.uz/")]
    [InlineData(PostSourceType.Web, "https://www.mstar.uz/Events/Page?page=2")]
    [InlineData(PostSourceType.Web, "https://mstar.uz:8443/events")]
    [InlineData(PostSourceType.YouTube, "https://www.youtube.com/@wowtwo")]
    [InlineData(PostSourceType.X, "https://x.com/wowtwo")]
    [InlineData(PostSourceType.Facebook, "https://www.facebook.com/wowtwo.uz")]
    [InlineData(PostSourceType.WhatsApp, "https://www.whatsapp.com/channel/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PostSourceType.Threads, "https://www.threads.com/@wowtwo")]
    [InlineData(PostSourceType.TikTok, "https://www.tiktok.com/@wowtwo")]
    [InlineData(PostSourceType.Telegram, "https://t.me/afisha_uz")]
    [InlineData(PostSourceType.Telegram, "https://t.me/a1b2")]
    [InlineData(PostSourceType.Telegram, "https://t.me/a1234567890123456789012345678901")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/mstar.uz/")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/teplostore_2022/")]
    public void Validate_ShouldAccept_WhenTheAddressIsInTheExactFormOfItsType(PostSourceType type, string url)
    {
        ContentSourceSpecChecks.SpecValid(Spec(type, new Uri(url))).Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldRefuse_WhenTheAddressIsMissingOrRelative()
    {
        foreach (var type in new[] { PostSourceType.Web, PostSourceType.Telegram, PostSourceType.Instagram })
        {
            AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(type, null!)));
            AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(type, new Uri("/events", UriKind.Relative))));
        }
    }

    [Theory]
    [InlineData(PostSourceType.Web, "ftp://mstar.uz/")]
    [InlineData(PostSourceType.Web, "mailto:desk@mstar.uz")]
    [InlineData(PostSourceType.Telegram, "tg://resolve?domain=afisha_uz")]
    [InlineData(PostSourceType.Instagram, "ftp://www.instagram.com/mstar.uz/")]
    public void Validate_ShouldRefuse_WhenTheAddressIsNotAbsoluteHttpOrHttps(PostSourceType type, string url)
    {
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(type, new Uri(url))));
    }

    [Theory]
    [InlineData(PostSourceType.Web, "https://mstar.uz/events#top")]
    [InlineData(PostSourceType.Web, "https://mstar.uz/#")]
    [InlineData(PostSourceType.Telegram, "https://t.me/afisha_uz#top")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/mstar.uz/#top")]
    public void Validate_ShouldRefuse_WhenTheAddressHasAFragment(PostSourceType type, string url)
    {
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(type, new Uri(url))));
    }

    [Theory]
    [InlineData(PostSourceType.Web, "https://Mstar.UZ/")]
    [InlineData(PostSourceType.Web, "HTTPS://mstar.uz/")]
    [InlineData(PostSourceType.Web, "https://mstar.uz")]
    [InlineData(PostSourceType.Web, "https://mstar.uz:443/")]
    [InlineData(PostSourceType.Web, "http://mstar.uz:80/")]
    [InlineData(PostSourceType.Web, "https://mstar.uz/events list")]
    [InlineData(PostSourceType.Telegram, "https://T.me/afisha_uz")]
    [InlineData(PostSourceType.Telegram, "https://t.me:443/afisha_uz")]
    [InlineData(PostSourceType.Instagram, "https://WWW.instagram.com/mstar.uz/")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com:443/mstar.uz/")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/mstar uz/")]
    public void Validate_ShouldRefuse_WhenTheAddressIsNotItsOwnAbsoluteForm(PostSourceType type, string url)
    {
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(type, new Uri(url))));
    }

    [Fact]
    public void Validate_ShouldRefuse_WhenTheAddressIsOverTheLengthLimitMeasuredOnTheOneString()
    {
        const string root = "https://mstar.uz/";
        var atLimit = new Uri(root.PadRight(ContentSourceConstants.MaxUrlLength, 'p'));

        ContentSourceSpecChecks.SpecValid(Spec(PostSourceType.Web, atLimit)).Should().BeEmpty();
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(PostSourceType.Web, new Uri(atLimit.AbsoluteUri + "p"))));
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
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(PostSourceType.Telegram, new Uri(url))));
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
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(PostSourceType.Instagram, new Uri(url))));
    }

    [Fact]
    public void Validate_ShouldTakeATelegramOrInstagramAddressOnlyFromItsOwnType()
    {
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(PostSourceType.Telegram, new Uri("https://www.instagram.com/mstar.uz/"))));
        AssertRefused(ContentSourceSpecChecks.SpecValid(Spec(PostSourceType.Instagram, new Uri("https://t.me/afisha_uz"))));
        ContentSourceSpecChecks.SpecValid(Spec(PostSourceType.Web, new Uri("https://t.me/afisha_uz"))).Should().BeEmpty();
    }

    [Fact]
    public void Web_ShouldBuildASpecificationAtTheHost_WhenGivenAHostAndAReadMethod()
    {
        var spec = PostSourceSpecs.Web("mstar.uz", ContentSourceReadMethod.Sitemap);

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
        var spec = PostSourceSpecs.Telegram("afisha_uz");

        spec.PlatformInstanceType.Should().Be(PlatformInstanceType.Telegram);
        spec.Url.AbsoluteUri.Should().Be("https://t.me/afisha_uz");
        spec.ReadMethod.Should().Be(ContentSourceReadMethod.Page);
    }

    [Fact]
    public void Instagram_ShouldBuildASpecificationAtTheAccount_WhenGivenAnAccount()
    {
        var spec = PostSourceSpecs.Instagram("mstar.uz");

        spec.PlatformInstanceType.Should().Be(PlatformInstanceType.Instagram);
        spec.Url.AbsoluteUri.Should().Be("https://www.instagram.com/mstar.uz/");
        spec.ReadMethod.Should().Be(ContentSourceReadMethod.Api);
    }

    [Fact]
    public void Builders_ShouldProduceSpecificationsTheValidatorAccepts()
    {
        ContentSourceSpecChecks.SpecValid(PostSourceSpecs.Web("mstar.uz", ContentSourceReadMethod.Sitemap)).Should().BeEmpty();
        ContentSourceSpecChecks.SpecValid(PostSourceSpecs.Telegram("afisha_uz")).Should().BeEmpty();
        ContentSourceSpecChecks.SpecValid(PostSourceSpecs.Telegram("@afisha_uz")).Should().BeEmpty();
        ContentSourceSpecChecks.SpecValid(PostSourceSpecs.Instagram("mstar.uz")).Should().BeEmpty();
    }

    [Theory]
    [InlineData(PostSourceType.X, "WoWTwo", "https://x.com/wowtwo")]
    [InlineData(PostSourceType.Facebook, "WoWTwo.uz", "https://www.facebook.com/wowtwo.uz")]
    [InlineData(PostSourceType.WhatsApp, "0029VaAbCdEfGhIjKlMnOp", "https://www.whatsapp.com/channel/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PostSourceType.YouTube, "@WoWTwo", "https://www.youtube.com/@wowtwo")]
    [InlineData(PostSourceType.Threads, "@wowtwo", "https://www.threads.com/@wowtwo")]
    [InlineData(PostSourceType.TikTok, "wowtwo", "https://www.tiktok.com/@wowtwo")]
    public void Platform_ShouldBuildASpecificationAtTheExactAddressTheValidatorAccepts_WhenGivenAHandle(PostSourceType type, string handle, string url)
    {
        var spec = PostSourceSpecs.Platform(type, handle);

        spec.PlatformInstanceType.Should().Be(type.ToPlatformInstanceType());
        spec.Url.AbsoluteUri.Should().Be(url);
        spec.ReadMethod.Should().Be(ContentSourceReadMethod.Page);
        ContentSourceSpecChecks.SpecValid(spec).Should().BeEmpty();
    }

    [Theory]
    [InlineData(PostSourceType.Web)]
    [InlineData(PostSourceType.Telegram)]
    [InlineData(PostSourceType.Instagram)]
    public void Platform_ShouldRefuse_WhenTheTypeHasItsOwnBuilder(PostSourceType type)
    {
        var build = () => PostSourceSpecs.Platform(type, "wowtwo");

        build.Should().Throw<ArgumentException>();
    }

    private static ContentSourceSpec Spec(PostSourceType type, Uri url) => new()
    {
        Key = new ContentSourceKey("mstar_uz_source"),
        ContentPublisherKey = new OrganizationKey("mstar_uz"),
        Name = "Mstar",
        PlatformInstanceType = type.ToPlatformInstanceType(),
        Url = url,
        ReadMethod = type == PostSourceType.Instagram ? ContentSourceReadMethod.Api : ContentSourceReadMethod.Page,
    };

    private static void AssertRefused(IReadOnlyList<string> failures)
    {
        failures.Should().ContainSingle().Which.Should().StartWith(nameof(ContentSourceSpec.Url) + ": ");
    }
}
