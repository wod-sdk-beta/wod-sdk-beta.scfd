using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Validators;
using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;

namespace Scfd.Tests.Unit.Registration;

/// <summary>A source address is validated strictly and never rewritten: the spec validator accepts the exact form of each type and
/// refuses every other value as a failure on the address, and the specification builders produce the exact form.</summary>
public sealed class PostSourceUrlTests
{
    private readonly IValidator<PostSourceSpec> validator =
        new FluentValidationAdapter<PostSourceSpec>([new PostSourceSpecValidator()]);

    [Theory]
    [InlineData(PostSourceType.Web, "https://mstar.uz/")]
    [InlineData(PostSourceType.Web, "http://olx.uz/")]
    [InlineData(PostSourceType.Web, "https://www.mstar.uz/Events/Page?page=2")]
    [InlineData(PostSourceType.Web, "https://mstar.uz:8443/events")]
    [InlineData(PostSourceType.YouTube, "https://www.youtube.com/@wowtwo")]
    [InlineData(PostSourceType.Telegram, "https://t.me/afisha_uz")]
    [InlineData(PostSourceType.Telegram, "https://t.me/a1b2")]
    [InlineData(PostSourceType.Telegram, "https://t.me/a1234567890123456789012345678901")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/mstar.uz/")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/teplostore_2022/")]
    public void Validate_ShouldAccept_WhenTheAddressIsInTheExactFormOfItsType(PostSourceType type, string url)
    {
        validator.Validate(Spec(type, new Uri(url))).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldRefuse_WhenTheAddressIsMissingOrRelative()
    {
        foreach (var type in new[] { PostSourceType.Web, PostSourceType.Telegram, PostSourceType.Instagram })
        {
            AssertRefused(validator.Validate(Spec(type, null!)));
            AssertRefused(validator.Validate(Spec(type, new Uri("/events", UriKind.Relative))));
        }
    }

    [Theory]
    [InlineData(PostSourceType.Web, "ftp://mstar.uz/")]
    [InlineData(PostSourceType.Web, "mailto:desk@mstar.uz")]
    [InlineData(PostSourceType.Telegram, "tg://resolve?domain=afisha_uz")]
    [InlineData(PostSourceType.Instagram, "ftp://www.instagram.com/mstar.uz/")]
    public void Validate_ShouldRefuse_WhenTheAddressIsNotAbsoluteHttpOrHttps(PostSourceType type, string url)
    {
        AssertRefused(validator.Validate(Spec(type, new Uri(url))));
    }

    [Theory]
    [InlineData(PostSourceType.Web, "https://mstar.uz/events#top")]
    [InlineData(PostSourceType.Web, "https://mstar.uz/#")]
    [InlineData(PostSourceType.Telegram, "https://t.me/afisha_uz#top")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/mstar.uz/#top")]
    public void Validate_ShouldRefuse_WhenTheAddressHasAFragment(PostSourceType type, string url)
    {
        AssertRefused(validator.Validate(Spec(type, new Uri(url))));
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
        AssertRefused(validator.Validate(Spec(type, new Uri(url))));
    }

    [Fact]
    public void Validate_ShouldRefuse_WhenTheAddressIsOverTheLengthLimitMeasuredOnTheOneString()
    {
        const string root = "https://mstar.uz/";
        var atLimit = new Uri(root.PadRight(PostSourceConstants.MaxUrlLength, 'p'));

        validator.Validate(Spec(PostSourceType.Web, atLimit)).Should().BeNull();
        AssertRefused(validator.Validate(Spec(PostSourceType.Web, new Uri(atLimit.AbsoluteUri + "p"))));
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
        AssertRefused(validator.Validate(Spec(PostSourceType.Telegram, new Uri(url))));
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
        AssertRefused(validator.Validate(Spec(PostSourceType.Instagram, new Uri(url))));
    }

    [Fact]
    public void Validate_ShouldTakeATelegramOrInstagramAddressOnlyFromItsOwnType()
    {
        AssertRefused(validator.Validate(Spec(PostSourceType.Telegram, new Uri("https://www.instagram.com/mstar.uz/"))));
        AssertRefused(validator.Validate(Spec(PostSourceType.Instagram, new Uri("https://t.me/afisha_uz"))));
        validator.Validate(Spec(PostSourceType.Web, new Uri("https://t.me/afisha_uz"))).Should().BeNull();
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
    public void Builders_ShouldProduceSpecificationsTheValidatorAccepts()
    {
        validator.Validate(PostSourceSpecs.Web("mstar.uz", PostSourceReadMethod.Sitemap)).Should().BeNull();
        validator.Validate(PostSourceSpecs.Telegram("afisha_uz")).Should().BeNull();
        validator.Validate(PostSourceSpecs.Telegram("@afisha_uz")).Should().BeNull();
        validator.Validate(PostSourceSpecs.Instagram("mstar.uz")).Should().BeNull();
    }

    private static PostSourceSpec Spec(PostSourceType type, Uri url) => new()
    {
        Key = "mstar_uz_source",
        PostPublisherKey = "mstar_uz",
        Name = "Mstar",
        Type = type,
        Url = url,
        ReadMethod = PostSourceReadMethod.Page,
    };

    private static void AssertRefused(ValidationError? error)
    {
        error.Should().NotBeNull();
        error!.Failures.Should().ContainSingle().Which.Property.Should().Be(nameof(PostSourceSpec.Url));
    }
}
