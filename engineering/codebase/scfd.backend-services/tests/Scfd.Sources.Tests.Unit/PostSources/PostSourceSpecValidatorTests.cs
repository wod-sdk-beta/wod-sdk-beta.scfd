using System.Text.RegularExpressions;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Validation;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Models;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Validators;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Constants;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace Scfd.Sources.Tests.Unit.PostSources;

public sealed class PostSourceSpecValidatorTests
{
    private readonly IValidator<PostSourceSpec> validator =
        new FluentValidationAdapter<PostSourceSpec>([new PostSourceSpecValidator()]);

    private const string WhatsAppChannelId = "0029VaAbCdEfGhIjKlMnOp";

    // The pairs the specification allows, written out so the test pins the rule rather than mirrors the constants.
    private static readonly Dictionary<PostSourceType, PostSourceReadMethod[]> AllowedReadMethods = new()
    {
        [PostSourceType.Web] = [PostSourceReadMethod.Page, PostSourceReadMethod.Sitemap, PostSourceReadMethod.Feed, PostSourceReadMethod.Api],
        [PostSourceType.Telegram] = [PostSourceReadMethod.Page],
        [PostSourceType.Instagram] = [PostSourceReadMethod.Api],
        [PostSourceType.X] = [PostSourceReadMethod.Page],
        [PostSourceType.Facebook] = [PostSourceReadMethod.Page],
        [PostSourceType.WhatsApp] = [PostSourceReadMethod.Page],
        [PostSourceType.YouTube] = [PostSourceReadMethod.Page],
        [PostSourceType.Threads] = [PostSourceReadMethod.Page],
        [PostSourceType.TikTok] = [PostSourceReadMethod.Page],
    };

    [Fact]
    public void Validate_ShouldAcceptAWebSource()
    {
        validator.Validate(CreateSpec()).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldRejectAMissingSpecification()
    {
        AssertInvalid(validator.Validate(null!), string.Empty);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Olx_uz_website")]
    [InlineData("olx_uz_website\n")]
    public void Validate_ShouldRejectAKeyThatIsNotLowercaseSnakeCase(string key)
    {
        AssertInvalid(validator.Validate(CreateSpec() with { Key = key }), nameof(PostSourceSpec.Key));
    }

    [Fact]
    public void Validate_ShouldExplainAWhitespaceKeyAsNotSnakeCase()
    {
        var error = validator.Validate(CreateSpec() with { Key = " olx_uz_website" });

        error!.Failures.Should().ContainSingle(failure => failure.Property == nameof(PostSourceSpec.Key))
            .Which.Message.Should().Be("Supply the post source key in lowercase snake_case.");
    }

    [Fact]
    public void Validate_ShouldAcceptAKeyThatDoesNotStartWithThePublisherKey()
    {
        validator.Validate(CreateSpec() with { Key = "other_publisher_website" }).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldAcceptAKeyAtTheLimitAndRejectOneOverIt()
    {
        var atLimit = new string('k', PostSourceConstants.MaxKeyLength);

        validator.Validate(CreateSpec() with { Key = atLimit }).Should().BeNull();
        AssertInvalid(validator.Validate(CreateSpec() with { Key = atLimit + "k" }), nameof(PostSourceSpec.Key));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Olx_uz")]
    public void Validate_ShouldRejectANoncanonicalPublisherKey(string publisherKey)
    {
        AssertInvalid(validator.Validate(CreateSpec() with { PostPublisherKey = publisherKey }), nameof(PostSourceSpec.PostPublisherKey));
    }

    [Fact]
    public void Validate_ShouldRejectAnUndefinedType()
    {
        AssertInvalid(validator.Validate(CreateSpec() with { Type = (PostSourceType)int.MaxValue }), nameof(PostSourceSpec.Type));
    }

    [Fact]
    public void Validate_ShouldRejectANameWithOuterWhitespaceOrOverTheLimit()
    {
        AssertInvalid(validator.Validate(CreateSpec() with { Name = "" }), nameof(PostSourceSpec.Name));
        AssertInvalid(validator.Validate(CreateSpec() with { Name = "OLX " }), nameof(PostSourceSpec.Name));
        AssertInvalid(validator.Validate(CreateSpec() with { Name = new string('n', PostSourceConstants.MaxNameLength + 1) }), nameof(PostSourceSpec.Name));
    }

    [Fact]
    public void Validate_ShouldRequireAUrlFromEverySource()
    {
        foreach (var type in Enum.GetValues<PostSourceType>())
            AssertInvalid(validator.Validate(CreateSpec() with { Type = type, Url = null! }), nameof(PostSourceSpec.Url));
    }

    [Fact]
    public void Validate_ShouldRejectAUrlThatIsNotAbsoluteHttpOrHttpsOrIsOverTheLimit()
    {
        AssertInvalid(validator.Validate(CreateSpec() with { Url = new Uri("/events", UriKind.Relative) }), nameof(PostSourceSpec.Url));
        AssertInvalid(validator.Validate(CreateSpec() with { Url = new Uri("ftp://olx.uz/") }), nameof(PostSourceSpec.Url));
        AssertInvalid(validator.Validate(CreateSpec() with { Url = new Uri("mailto:desk@olx.uz") }), nameof(PostSourceSpec.Url));
        AssertInvalid(validator.Validate(CreateSpec() with { Url = new Uri("https://olx.uz/" + new string('p', PostSourceConstants.MaxUrlLength)) }), nameof(PostSourceSpec.Url));
        validator.Validate(CreateSpec() with { Url = new Uri("http://olx.uz/") }).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldAcceptEveryReadMethodItsTypeAllows()
    {
        foreach (var (type, readMethods) in AllowedReadMethods)
        foreach (var readMethod in readMethods)
            validator.Validate(CreateSpec(type) with { ReadMethod = readMethod }).Should().BeNull($"{type} is read by {readMethod}");
    }

    [Fact]
    public void Validate_ShouldRefuseEveryOtherPairAsAFailureOnTheReadMethod()
    {
        foreach (var type in Enum.GetValues<PostSourceType>())
        foreach (var readMethod in Enum.GetValues<PostSourceReadMethod>().Except(AllowedReadMethods[type]))
            AssertInvalid(validator.Validate(CreateSpec(type) with { ReadMethod = readMethod }), nameof(PostSourceSpec.ReadMethod));
    }

    [Theory]
    [InlineData(PostSourceType.Telegram, PostSourceReadMethod.Sitemap)]
    [InlineData(PostSourceType.Telegram, PostSourceReadMethod.Api)]
    [InlineData(PostSourceType.Instagram, PostSourceReadMethod.Page)]
    [InlineData(PostSourceType.Instagram, PostSourceReadMethod.Feed)]
    [InlineData(PostSourceType.X, PostSourceReadMethod.Api)]
    [InlineData(PostSourceType.Facebook, PostSourceReadMethod.Sitemap)]
    [InlineData(PostSourceType.WhatsApp, PostSourceReadMethod.Feed)]
    [InlineData(PostSourceType.YouTube, PostSourceReadMethod.Sitemap)]
    [InlineData(PostSourceType.Threads, PostSourceReadMethod.Api)]
    [InlineData(PostSourceType.TikTok, PostSourceReadMethod.Feed)]
    public void Validate_ShouldRefuseAReadMethodTheTypeDoesNotAllow(PostSourceType type, PostSourceReadMethod readMethod)
    {
        AssertInvalid(validator.Validate(CreateSpec(type) with { ReadMethod = readMethod }), nameof(PostSourceSpec.ReadMethod));
    }

    [Fact]
    public void PostSourceTypeConstants_ShouldHoldTheAllowedReadMethodsOfEveryType()
    {
        PostSourceTypeConstants.ReadMethods.Keys.Should().BeEquivalentTo(Enum.GetValues<PostSourceType>());

        foreach (var (type, readMethods) in AllowedReadMethods)
            PostSourceTypeConstants.ReadMethods[type].Should().BeEquivalentTo(readMethods);
    }

    [Theory]
    [InlineData(PostSourceType.Telegram, "https://t.me/olx_uz")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/olx.uz_2022/")]
    [InlineData(PostSourceType.X, "https://x.com/o")]
    [InlineData(PostSourceType.X, "https://x.com/olx_uz")]
    [InlineData(PostSourceType.X, "https://x.com/abcdefghijklmno")]
    [InlineData(PostSourceType.Facebook, "https://www.facebook.com/abcde")]
    [InlineData(PostSourceType.Facebook, "https://www.facebook.com/olx.uz.official")]
    [InlineData(PostSourceType.WhatsApp, "https://www.whatsapp.com/channel/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PostSourceType.WhatsApp, "https://www.whatsapp.com/channel/AAAAAAAAAAAAAAAAAAAA")]
    [InlineData(PostSourceType.WhatsApp, "https://www.whatsapp.com/channel/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(PostSourceType.YouTube, "https://www.youtube.com/@abc")]
    [InlineData(PostSourceType.YouTube, "https://www.youtube.com/@olx-uz_tv.official")]
    [InlineData(PostSourceType.Threads, "https://www.threads.com/@o")]
    [InlineData(PostSourceType.Threads, "https://www.threads.com/@olx.uz_official")]
    [InlineData(PostSourceType.TikTok, "https://www.tiktok.com/@ab")]
    [InlineData(PostSourceType.TikTok, "https://www.tiktok.com/@olx.uz_official")]
    public void Validate_ShouldAcceptThePlatformAddressInItsExactShape(PostSourceType type, string url)
    {
        validator.Validate(CreateSpec(type) with { Url = new Uri(url) }).Should().BeNull();
    }

    [Theory]
    [InlineData(PostSourceType.Telegram, "https://t.me/s/olx_uz")]
    [InlineData(PostSourceType.Telegram, "https://t.me/Olx_uz")]
    [InlineData(PostSourceType.Telegram, "https://t.me/olx_uz/")]
    [InlineData(PostSourceType.Telegram, "https://t.me/abc")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/olx_uz")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/Olx_uz/")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/olx-uz/")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/")]
    [InlineData(PostSourceType.Instagram, "https://www.instagram.com//")]
    [InlineData(PostSourceType.X, "https://x.com/")]
    [InlineData(PostSourceType.X, "https://x.com/Olx_uz")]
    [InlineData(PostSourceType.X, "https://x.com/olx.uz")]
    [InlineData(PostSourceType.X, "https://x.com/abcdefghijklmnop")]
    [InlineData(PostSourceType.X, "https://x.com/olx_uz/")]
    [InlineData(PostSourceType.X, "https://x.com/olx_uz?lang=en")]
    [InlineData(PostSourceType.X, "https://x.com/olx_uz/status/1")]
    [InlineData(PostSourceType.X, "https://twitter.com/olx_uz")]
    [InlineData(PostSourceType.X, "https://www.x.com/olx_uz")]
    [InlineData(PostSourceType.X, "http://x.com/olx_uz")]
    [InlineData(PostSourceType.Facebook, "https://www.facebook.com/")]
    [InlineData(PostSourceType.Facebook, "https://www.facebook.com/abcd")]
    [InlineData(PostSourceType.Facebook, "https://www.facebook.com/Olx.uz.official")]
    [InlineData(PostSourceType.Facebook, "https://www.facebook.com/olx_uz_official")]
    [InlineData(PostSourceType.Facebook, "https://www.facebook.com/olx.uz.official/")]
    [InlineData(PostSourceType.Facebook, "https://www.facebook.com/profile.php?id=100")]
    [InlineData(PostSourceType.Facebook, "https://facebook.com/olx.uz.official")]
    [InlineData(PostSourceType.Facebook, "https://m.facebook.com/olx.uz.official")]
    [InlineData(PostSourceType.WhatsApp, "https://www.whatsapp.com/channel/")]
    [InlineData(PostSourceType.WhatsApp, "https://www.whatsapp.com/channel/AAAAAAAAAAAAAAAAAAA")]
    [InlineData(PostSourceType.WhatsApp, "https://www.whatsapp.com/channel/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(PostSourceType.WhatsApp, "https://www.whatsapp.com/channel/0029VaAbCdEfGhIjKl-nOp")]
    [InlineData(PostSourceType.WhatsApp, "https://www.whatsapp.com/channel/0029VaAbCdEfGhIjKlMnOp/")]
    [InlineData(PostSourceType.WhatsApp, "https://www.whatsapp.com/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PostSourceType.WhatsApp, "https://whatsapp.com/channel/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PostSourceType.WhatsApp, "https://wa.me/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PostSourceType.WhatsApp, "https://chat.whatsapp.com/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PostSourceType.YouTube, "https://www.youtube.com/@")]
    [InlineData(PostSourceType.YouTube, "https://www.youtube.com/@ab")]
    [InlineData(PostSourceType.YouTube, "https://www.youtube.com/@Olx_uz")]
    [InlineData(PostSourceType.YouTube, "https://www.youtube.com/olx_uz")]
    [InlineData(PostSourceType.YouTube, "https://www.youtube.com/@olx_uz/")]
    [InlineData(PostSourceType.YouTube, "https://www.youtube.com/@olx_uz/videos")]
    [InlineData(PostSourceType.YouTube, "https://www.youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(PostSourceType.YouTube, "https://youtube.com/@olx_uz")]
    [InlineData(PostSourceType.YouTube, "https://m.youtube.com/@olx_uz")]
    [InlineData(PostSourceType.Threads, "https://www.threads.com/@")]
    [InlineData(PostSourceType.Threads, "https://www.threads.com/@Olx_uz")]
    [InlineData(PostSourceType.Threads, "https://www.threads.com/@olx-uz")]
    [InlineData(PostSourceType.Threads, "https://www.threads.com/olx_uz")]
    [InlineData(PostSourceType.Threads, "https://www.threads.com/@olx_uz/")]
    [InlineData(PostSourceType.Threads, "https://www.threads.com/@olx_uz/post/abc")]
    [InlineData(PostSourceType.Threads, "https://www.threads.com/@aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(PostSourceType.Threads, "https://www.threads.net/@olx_uz")]
    [InlineData(PostSourceType.Threads, "https://threads.com/@olx_uz")]
    [InlineData(PostSourceType.TikTok, "https://www.tiktok.com/@")]
    [InlineData(PostSourceType.TikTok, "https://www.tiktok.com/@o")]
    [InlineData(PostSourceType.TikTok, "https://www.tiktok.com/@Olx_uz")]
    [InlineData(PostSourceType.TikTok, "https://www.tiktok.com/@olx-uz")]
    [InlineData(PostSourceType.TikTok, "https://www.tiktok.com/olx_uz")]
    [InlineData(PostSourceType.TikTok, "https://www.tiktok.com/@olx_uz/")]
    [InlineData(PostSourceType.TikTok, "https://www.tiktok.com/@olx_uz/video/1")]
    [InlineData(PostSourceType.TikTok, "https://www.tiktok.com/@aaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(PostSourceType.TikTok, "https://tiktok.com/@olx_uz")]
    [InlineData(PostSourceType.TikTok, "https://vm.tiktok.com/@olx_uz")]
    public void Validate_ShouldRefuseAPlatformAddressOffItsShapeAsAFailureOnTheUrl(PostSourceType type, string url)
    {
        AssertInvalid(validator.Validate(CreateSpec(type) with { Url = new Uri(url) }), nameof(PostSourceSpec.Url));
    }

    [Fact]
    public void Validate_ShouldTakeAPlatformAddressOnlyFromItsOwnType()
    {
        foreach (var type in Enum.GetValues<PostSourceType>().Where(type => type != PostSourceType.Web))
        foreach (var other in Enum.GetValues<PostSourceType>().Where(other => other != type))
            AssertInvalid(validator.Validate(CreateSpec(type) with { Url = CreateSpec(other).Url }), nameof(PostSourceSpec.Url));
    }

    [Fact]
    public void Validate_ShouldAcceptAnyAbsoluteAddressFromAWebsite()
    {
        foreach (var type in Enum.GetValues<PostSourceType>())
            validator.Validate(CreateSpec() with { Url = CreateSpec(type).Url }).Should().BeNull();

        validator.Validate(CreateSpec() with { Url = new Uri("https://olx.uz/events?page=2") }).Should().BeNull();
    }

    [Theory]
    [InlineData("http://127.0.0.1/")]
    [InlineData("https://10.0.0.5/")]
    [InlineData("https://192.168.1.10:8443/events")]
    [InlineData("http://2130706433/")]
    [InlineData("https://[::1]/")]
    [InlineData("https://[2001:db8::1]/")]
    [InlineData("https://[2001:db8::1]:8443/events")]
    public void Validate_ShouldRefuseAnIpLiteralHostFromAWebsiteAsAFailureOnTheUrl(string url)
    {
        var error = validator.Validate(CreateSpec() with { Url = new Uri(url) });

        AssertInvalid(error, nameof(PostSourceSpec.Url));
        error!.Failures.Single().Message.Should().Contain("DNS host name").And.Contain("post source");
    }

    [Theory]
    [InlineData("https://olx.uz:8443/events")]
    [InlineData("https://1.2.3.4.nip.io/")]
    [InlineData("https://xn--80aswg.xn--p1ai/")]
    [InlineData("http://localhost/")]
    public void Validate_ShouldAcceptADnsHostFromAWebsiteEvenWhenItLooksLikeAnAddress(string url)
    {
        validator.Validate(CreateSpec() with { Url = new Uri(url) }).Should().BeNull();
    }

    [Theory]
    [InlineData("https://user:pw@olx.uz/")]
    [InlineData("https://user@olx.uz/events")]
    [InlineData("https://user:pw@olx.uz:8443/")]
    [InlineData("https://user:pw@[2001:db8::1]/")]
    public void Validate_ShouldRefuseUserInfoFromAWebsiteAsAFailureOnTheUrl(string url)
    {
        var error = validator.Validate(CreateSpec() with { Url = new Uri(url) });

        AssertInvalid(error, nameof(PostSourceSpec.Url));
        error!.Failures.Single().Message.Should().Contain("user information").And.Contain("post source");
    }

    [Fact]
    public void Validate_ShouldRefuseUserInfoFromEveryType()
    {
        foreach (var type in Enum.GetValues<PostSourceType>())
        {
            var address = CreateSpec(type).Url.AbsoluteUri;
            var withCredentials = new Uri(address.Replace("://", "://user:pw@", StringComparison.Ordinal));
            var error = validator.Validate(CreateSpec(type) with { Url = withCredentials });

            AssertInvalid(error, nameof(PostSourceSpec.Url));
            error!.Failures.Single().Message.Should().Contain("user information", type.ToString());
        }
    }

    [Fact]
    public void Validate_ShouldSayPostSourceInEveryRefusal_NeverBareSource()
    {
        var refused = new List<ValidationError?>
        {
            validator.Validate(null!),
            validator.Validate(CreateSpec() with { Name = "OLX " }),
            validator.Validate(CreateSpec() with { Url = null! }),
            validator.Validate(CreateSpec() with { Url = new Uri("ftp://olx.uz/") }),
            validator.Validate(CreateSpec() with { Url = new Uri("https://user:pw@olx.uz/") }),
            validator.Validate(CreateSpec() with { Url = new Uri("https://10.0.0.5/") }),
            validator.Validate(CreateSpec() with { Url = new Uri("https://olx.uz/#top") }),
            validator.Validate(CreateSpec() with { Url = new Uri("HTTPS://olx.uz/") }),
            validator.Validate(CreateSpec() with { Url = new Uri("https://olx.uz/" + new string('p', PostSourceConstants.MaxUrlLength)) }),
            validator.Validate(CreateSpec(PostSourceType.Telegram) with { Url = new Uri("https://t.me/s/olx_uz") }),
            validator.Validate(CreateSpec(PostSourceType.Telegram) with { ReadMethod = PostSourceReadMethod.Api }),
        };

        refused.Should().OnlyContain(error => error != null);
        refused.SelectMany(error => error!.Failures).Select(failure => failure.Message).Should()
            .OnlyContain(message => !Regex.IsMatch(message, @"(?<!post )\b[Ss]ource\b"));
    }

    [Fact]
    public void Validate_ShouldRejectAnUndefinedReadMethod()
    {
        foreach (var type in Enum.GetValues<PostSourceType>())
            AssertInvalid(
                validator.Validate(CreateSpec(type) with { ReadMethod = (PostSourceReadMethod)int.MaxValue }),
                nameof(PostSourceSpec.ReadMethod));
    }

    private static PostSourceSpec CreateSpec(PostSourceType type = PostSourceType.Web) => new()
    {
        Key = "olx_uz_website",
        PostPublisherKey = "olx_uz",
        Name = "OLX",
        Type = type,
        Url = new Uri(type switch
        {
            PostSourceType.Telegram => "https://t.me/olx_uz",
            PostSourceType.Instagram => "https://www.instagram.com/olx_uz/",
            PostSourceType.X => "https://x.com/olx_uz",
            PostSourceType.Facebook => "https://www.facebook.com/olx.uz",
            PostSourceType.WhatsApp => $"https://www.whatsapp.com/channel/{WhatsAppChannelId}",
            PostSourceType.YouTube => "https://www.youtube.com/@olx_uz",
            PostSourceType.Threads => "https://www.threads.com/@olx_uz",
            PostSourceType.TikTok => "https://www.tiktok.com/@olx_uz",
            _ => "https://olx.uz/",
        }),
        ReadMethod = AllowedReadMethods[type][0],
    };

    private static void AssertInvalid(ValidationError? error, string field)
    {
        error.Should().NotBeNull();
        error!.Failures.Should().ContainSingle(failure => failure.Property == field);
    }
}
