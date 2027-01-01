using System.Text.RegularExpressions;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Constants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Eca.Testing.ContentSources;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace Eca.Testing.Tests.Unit.ContentSources;

public sealed class ContentSourceSpecChecksTests
{
    private const string WhatsAppChannelId = "0029VaAbCdEfGhIjKlMnOp";

    // The pairs the specification allows, written out so the test pins the rule rather than mirrors the constants.
    private static readonly Dictionary<PlatformInstanceType, ContentSourceReadMethod[]> AllowedReadMethods = new()
    {
        [PlatformInstanceType.Other] = [ContentSourceReadMethod.Page, ContentSourceReadMethod.Sitemap, ContentSourceReadMethod.Feed, ContentSourceReadMethod.Api],
        [PlatformInstanceType.Telegram] = [ContentSourceReadMethod.Page],
        [PlatformInstanceType.Instagram] = [ContentSourceReadMethod.Api],
        [PlatformInstanceType.X] = [ContentSourceReadMethod.Page],
        [PlatformInstanceType.Facebook] = [ContentSourceReadMethod.Page],
        [PlatformInstanceType.WhatsApp] = [ContentSourceReadMethod.Page],
        [PlatformInstanceType.YouTube] = [ContentSourceReadMethod.Page],
        [PlatformInstanceType.Threads] = [ContentSourceReadMethod.Page],
        [PlatformInstanceType.TikTok] = [ContentSourceReadMethod.Page],
    };

    [Fact]
    public void Validate_ShouldAcceptAWebSource()
    {
        ContentSourceSpecChecks.SpecValid(CreateSpec()).Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldRejectAMissingSpecification()
    {
        AssertInvalid(ContentSourceSpecChecks.SpecValid(null!), string.Empty);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Olx_uz_website")]
    [InlineData("olx_uz_website\n")]
    public void Validate_ShouldRejectAKeyThatIsNotLowercaseSnakeCase(string key)
    {
        AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec() with { Key = new ContentSourceKey(key) }), nameof(ContentSourceSpec.Key));
    }

    [Fact]
    public void Validate_ShouldExplainAWhitespaceKeyAsNotSnakeCase()
    {
        var error = ContentSourceSpecChecks.SpecValid(CreateSpec() with { Key = new ContentSourceKey(" olx_uz_website") });

        error.Should().ContainSingle().Which.Should().Be(nameof(ContentSourceSpec.Key) + ": " + "Supply the content source key in lowercase snake_case.");
    }

    [Fact]
    public void Validate_ShouldAcceptAKeyThatDoesNotStartWithThePublisherKey()
    {
        ContentSourceSpecChecks.SpecValid(CreateSpec() with { Key = new ContentSourceKey("other_publisher_website") }).Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldAcceptAKeyAtTheLimitAndRejectOneOverIt()
    {
        var atLimit = new string('k', ContentSourceKey.MaxLength);

        ContentSourceSpecChecks.SpecValid(CreateSpec() with { Key = new ContentSourceKey(atLimit) }).Should().BeEmpty();
        AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec() with { Key = new ContentSourceKey(atLimit + "k") }), nameof(ContentSourceSpec.Key));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Olx_uz")]
    public void Validate_ShouldRejectANoncanonicalPublisherKey(string publisherKey)
    {
        AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec() with { ContentPublisherKey = new OrganizationKey(publisherKey) }), nameof(ContentSourceSpec.ContentPublisherKey));
    }

    [Fact]
    public void Validate_ShouldExplainAnOrganizationKeyThatIsNotSnakeCase()
    {
        var error = ContentSourceSpecChecks.SpecValid(CreateSpec() with { ContentPublisherKey = new OrganizationKey("Olx_uz") });

        error.Should().ContainSingle().Which.Should().Be(nameof(ContentSourceSpec.ContentPublisherKey) + ": " + "Supply the organization key in lowercase snake_case.");
    }

    [Fact]
    public void Validate_ShouldRejectAnUnsetKeyAndAnUnsetPublisherKey_WithOneFailureEach()
    {
        AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec() with { Key = default }), nameof(ContentSourceSpec.Key));
        AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec() with { ContentPublisherKey = default }), nameof(ContentSourceSpec.ContentPublisherKey));
    }

    [Fact]
    public void Validate_ShouldRejectAnUndefinedType()
    {
        AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec() with { PlatformInstanceType = (PlatformInstanceType)int.MaxValue }), nameof(ContentSourceSpec.PlatformInstanceType));
    }

    [Fact]
    public void Validate_ShouldRequireAUrlFromEverySource()
    {
        foreach (var type in Enum.GetValues<PlatformInstanceType>())
            AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec() with { PlatformInstanceType = type, Url = null! }), nameof(ContentSourceSpec.Url));
    }

    [Fact]
    public void Validate_ShouldAcceptEveryReadMethodItsTypeAllows()
    {
        foreach (var (type, readMethods) in AllowedReadMethods)
        foreach (var readMethod in readMethods)
            ContentSourceSpecChecks.SpecValid(CreateSpec(type) with { ReadMethod = readMethod }).Should().BeEmpty($"{type} is read by {readMethod}");
    }

    [Fact]
    public void Validate_ShouldRefuseEveryOtherPairAsAFailureOnTheReadMethod()
    {
        foreach (var type in Enum.GetValues<PlatformInstanceType>())
        foreach (var readMethod in Enum.GetValues<ContentSourceReadMethod>().Except(AllowedReadMethods[type]))
            AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec(type) with { ReadMethod = readMethod }), nameof(ContentSourceSpec.ReadMethod));
    }

    [Theory]
    [InlineData(PlatformInstanceType.Telegram, ContentSourceReadMethod.Sitemap)]
    [InlineData(PlatformInstanceType.Telegram, ContentSourceReadMethod.Api)]
    [InlineData(PlatformInstanceType.Instagram, ContentSourceReadMethod.Page)]
    [InlineData(PlatformInstanceType.Instagram, ContentSourceReadMethod.Feed)]
    [InlineData(PlatformInstanceType.X, ContentSourceReadMethod.Api)]
    [InlineData(PlatformInstanceType.Facebook, ContentSourceReadMethod.Sitemap)]
    [InlineData(PlatformInstanceType.WhatsApp, ContentSourceReadMethod.Feed)]
    [InlineData(PlatformInstanceType.YouTube, ContentSourceReadMethod.Sitemap)]
    [InlineData(PlatformInstanceType.Threads, ContentSourceReadMethod.Api)]
    [InlineData(PlatformInstanceType.TikTok, ContentSourceReadMethod.Feed)]
    public void Validate_ShouldRefuseAReadMethodTheTypeDoesNotAllow(PlatformInstanceType type, ContentSourceReadMethod readMethod)
    {
        AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec(type) with { ReadMethod = readMethod }), nameof(ContentSourceSpec.ReadMethod));
    }

    [Theory]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/olx_uz")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com/olx.uz_2022/")]
    [InlineData(PlatformInstanceType.X, "https://x.com/o")]
    [InlineData(PlatformInstanceType.X, "https://x.com/olx_uz")]
    [InlineData(PlatformInstanceType.X, "https://x.com/abcdefghijklmno")]
    [InlineData(PlatformInstanceType.Facebook, "https://www.facebook.com/abcde")]
    [InlineData(PlatformInstanceType.Facebook, "https://www.facebook.com/olx.uz.official")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://www.whatsapp.com/channel/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://www.whatsapp.com/channel/AAAAAAAAAAAAAAAAAAAA")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://www.whatsapp.com/channel/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(PlatformInstanceType.YouTube, "https://www.youtube.com/@abc")]
    [InlineData(PlatformInstanceType.YouTube, "https://www.youtube.com/@olx-uz_tv.official")]
    [InlineData(PlatformInstanceType.Threads, "https://www.threads.com/@o")]
    [InlineData(PlatformInstanceType.Threads, "https://www.threads.com/@olx.uz_official")]
    [InlineData(PlatformInstanceType.TikTok, "https://www.tiktok.com/@ab")]
    [InlineData(PlatformInstanceType.TikTok, "https://www.tiktok.com/@olx.uz_official")]
    public void Validate_ShouldAcceptThePlatformAddressInItsExactShape(PlatformInstanceType type, string url)
    {
        ContentSourceSpecChecks.SpecValid(CreateSpec(type) with { Url = new Uri(url) }).Should().BeEmpty();
    }

    [Theory]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/s/olx_uz")]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/Olx_uz")]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/olx_uz/")]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/abc")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com/olx_uz")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com/Olx_uz/")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com/olx-uz/")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com//")]
    [InlineData(PlatformInstanceType.X, "https://x.com/")]
    [InlineData(PlatformInstanceType.X, "https://x.com/Olx_uz")]
    [InlineData(PlatformInstanceType.X, "https://x.com/olx.uz")]
    [InlineData(PlatformInstanceType.X, "https://x.com/abcdefghijklmnop")]
    [InlineData(PlatformInstanceType.X, "https://x.com/olx_uz/")]
    [InlineData(PlatformInstanceType.X, "https://x.com/olx_uz?lang=en")]
    [InlineData(PlatformInstanceType.X, "https://x.com/olx_uz/status/1")]
    [InlineData(PlatformInstanceType.X, "https://twitter.com/olx_uz")]
    [InlineData(PlatformInstanceType.X, "https://www.x.com/olx_uz")]
    [InlineData(PlatformInstanceType.X, "http://x.com/olx_uz")]
    [InlineData(PlatformInstanceType.Facebook, "https://www.facebook.com/")]
    [InlineData(PlatformInstanceType.Facebook, "https://www.facebook.com/abcd")]
    [InlineData(PlatformInstanceType.Facebook, "https://www.facebook.com/Olx.uz.official")]
    [InlineData(PlatformInstanceType.Facebook, "https://www.facebook.com/olx_uz_official")]
    [InlineData(PlatformInstanceType.Facebook, "https://www.facebook.com/olx.uz.official/")]
    [InlineData(PlatformInstanceType.Facebook, "https://www.facebook.com/profile.php?id=100")]
    [InlineData(PlatformInstanceType.Facebook, "https://facebook.com/olx.uz.official")]
    [InlineData(PlatformInstanceType.Facebook, "https://m.facebook.com/olx.uz.official")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://www.whatsapp.com/channel/")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://www.whatsapp.com/channel/AAAAAAAAAAAAAAAAAAA")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://www.whatsapp.com/channel/aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://www.whatsapp.com/channel/0029VaAbCdEfGhIjKl-nOp")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://www.whatsapp.com/channel/0029VaAbCdEfGhIjKlMnOp/")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://www.whatsapp.com/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://whatsapp.com/channel/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://wa.me/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://chat.whatsapp.com/0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PlatformInstanceType.YouTube, "https://www.youtube.com/@")]
    [InlineData(PlatformInstanceType.YouTube, "https://www.youtube.com/@ab")]
    [InlineData(PlatformInstanceType.YouTube, "https://www.youtube.com/@Olx_uz")]
    [InlineData(PlatformInstanceType.YouTube, "https://www.youtube.com/olx_uz")]
    [InlineData(PlatformInstanceType.YouTube, "https://www.youtube.com/@olx_uz/")]
    [InlineData(PlatformInstanceType.YouTube, "https://www.youtube.com/@olx_uz/videos")]
    [InlineData(PlatformInstanceType.YouTube, "https://www.youtube.com/channel/UCaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(PlatformInstanceType.YouTube, "https://youtube.com/@olx_uz")]
    [InlineData(PlatformInstanceType.YouTube, "https://m.youtube.com/@olx_uz")]
    [InlineData(PlatformInstanceType.Threads, "https://www.threads.com/@")]
    [InlineData(PlatformInstanceType.Threads, "https://www.threads.com/@Olx_uz")]
    [InlineData(PlatformInstanceType.Threads, "https://www.threads.com/@olx-uz")]
    [InlineData(PlatformInstanceType.Threads, "https://www.threads.com/olx_uz")]
    [InlineData(PlatformInstanceType.Threads, "https://www.threads.com/@olx_uz/")]
    [InlineData(PlatformInstanceType.Threads, "https://www.threads.com/@olx_uz/post/abc")]
    [InlineData(PlatformInstanceType.Threads, "https://www.threads.com/@aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(PlatformInstanceType.Threads, "https://www.threads.net/@olx_uz")]
    [InlineData(PlatformInstanceType.Threads, "https://threads.com/@olx_uz")]
    [InlineData(PlatformInstanceType.TikTok, "https://www.tiktok.com/@")]
    [InlineData(PlatformInstanceType.TikTok, "https://www.tiktok.com/@o")]
    [InlineData(PlatformInstanceType.TikTok, "https://www.tiktok.com/@Olx_uz")]
    [InlineData(PlatformInstanceType.TikTok, "https://www.tiktok.com/@olx-uz")]
    [InlineData(PlatformInstanceType.TikTok, "https://www.tiktok.com/olx_uz")]
    [InlineData(PlatformInstanceType.TikTok, "https://www.tiktok.com/@olx_uz/")]
    [InlineData(PlatformInstanceType.TikTok, "https://www.tiktok.com/@olx_uz/video/1")]
    [InlineData(PlatformInstanceType.TikTok, "https://www.tiktok.com/@aaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(PlatformInstanceType.TikTok, "https://tiktok.com/@olx_uz")]
    [InlineData(PlatformInstanceType.TikTok, "https://vm.tiktok.com/@olx_uz")]
    public void Validate_ShouldRefuseAPlatformAddressOffItsShapeAsAFailureOnTheUrl(PlatformInstanceType type, string url)
    {
        AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec(type) with { Url = new Uri(url) }), nameof(ContentSourceSpec.Url));
    }

    [Fact]
    public void Validate_ShouldTakeAPlatformAddressOnlyFromItsOwnType()
    {
        foreach (var type in Enum.GetValues<PlatformInstanceType>().Where(type => type != PlatformInstanceType.Other))
        foreach (var other in Enum.GetValues<PlatformInstanceType>().Where(other => other != type))
            AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec(type) with { Url = CreateSpec(other).Url }), nameof(ContentSourceSpec.Url));
    }

    [Fact]
    public void Validate_ShouldAcceptAnyAbsoluteAddressFromAWebsite()
    {
        foreach (var type in Enum.GetValues<PlatformInstanceType>())
            ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = CreateSpec(type).Url }).Should().BeEmpty();

        ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = new Uri("https://olx.uz/events?page=2") }).Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldRefuseUserInfoFromEveryType()
    {
        foreach (var type in Enum.GetValues<PlatformInstanceType>())
        {
            var address = CreateSpec(type).Url.AbsoluteUri;
            var withCredentials = new Uri(address.Replace("://", "://user:pw@", StringComparison.Ordinal));
            var error = ContentSourceSpecChecks.SpecValid(CreateSpec(type) with { Url = withCredentials });

            AssertInvalid(error, nameof(ContentSourceSpec.Url));
            error.Single().Should().Contain("user information", type.ToString());
        }
    }

    [Fact]
    public void Validate_ShouldSayContentSourceInEveryRefusal_NeverBareSource()
    {
        var refused = new List<IReadOnlyList<string>>
        {
            ContentSourceSpecChecks.SpecValid(null!),
            ContentSourceSpecChecks.SpecValid(CreateSpec() with { Name = "OLX " }),
            ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = null! }),
            ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = new Uri("ftp://olx.uz/") }),
            ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = new Uri("https://user:pw@olx.uz/") }),
            ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = new Uri("https://10.0.0.5/") }),
            ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = new Uri("https://olx.uz/#top") }),
            ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = new Uri("HTTPS://olx.uz/") }),
            ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = new Uri("https://olx.uz/" + new string('p', ContentSourceConstants.MaxUrlLength)) }),
            ContentSourceSpecChecks.SpecValid(CreateSpec(PlatformInstanceType.Telegram) with { Url = new Uri("https://t.me/s/olx_uz") }),
            ContentSourceSpecChecks.SpecValid(CreateSpec(PlatformInstanceType.Telegram) with { ReadMethod = ContentSourceReadMethod.Api }),
        };

        refused.Should().OnlyContain(error => error.Count > 0);
        refused.SelectMany(error => error).Should()
            .OnlyContain(message => !Regex.IsMatch(message, @"(?<!content )\b[Ss]ource\b"));
    }

    [Fact]
    public void Validate_ShouldRejectAnUndefinedReadMethod()
    {
        foreach (var type in Enum.GetValues<PlatformInstanceType>())
            AssertInvalid(
                ContentSourceSpecChecks.SpecValid(CreateSpec(type) with { ReadMethod = (ContentSourceReadMethod)int.MaxValue }),
                nameof(ContentSourceSpec.ReadMethod));
    }

    /// <summary>The URL checks run on the URL under the content source wording, the DNS host rule for a website only.</summary>
    [Fact]
    public void Validate_ShouldRunTheUrlChecksOnTheUrl_WithTheDnsHostRuleForAWebsiteOnly()
    {
        ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = new Uri("https://-host.example/") }).Should().ContainSingle()
            .Which.Should().StartWith("Url: ").And.Contain("content source URL").And.Contain("DNS host name");
        ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = new Uri("https://10.0.0.5/") }).Should().ContainSingle()
            .Which.Should().Contain("DNS host name");
        AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = new Uri("ftp://olx.uz/") }), nameof(ContentSourceSpec.Url));
        AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec() with { Url = new Uri("https://olx.uz/" + new string('p', ContentSourceConstants.MaxUrlLength)) }), nameof(ContentSourceSpec.Url));
        ContentSourceSpecChecks.SpecValid(CreateSpec(PlatformInstanceType.Telegram) with { Url = new Uri("https://10.0.0.5/") }).Should().ContainSingle()
            .Which.Should().NotContain("DNS host name");
    }

    /// <summary>The text check runs on the name, within the content source name limit.</summary>
    [Fact]
    public void Validate_ShouldRunTheTextCheckOnTheName_WithinItsLimit()
    {
        ContentSourceSpecChecks.SpecValid(CreateSpec() with { Name = "OLX " }).Should().ContainSingle()
            .Which.Should().StartWith("Name: ").And.Contain("content source name");
        AssertInvalid(ContentSourceSpecChecks.SpecValid(CreateSpec() with { Name = new string('n', ContentSourceConstants.MaxNameLength + 1) }), nameof(ContentSourceSpec.Name));
    }

    /// <summary>G6: two specifications that share a key fail once, on the key.</summary>
    [Fact]
    public void SpecsValid_ShouldReturnTheFailure_AndNotThrow_ForASpecificationWithARelativeUrl()
    {
        var specs = new[] { CreateSpec() with { Url = new Uri("/events", UriKind.Relative) } };

        var failures = ContentSourceSpecChecks.SpecsValid(specs);

        failures.Should().NotBeEmpty().And.OnlyContain(failure => failure.Contains("Url: ", StringComparison.Ordinal));
    }

    [Fact]
    public void SpecsValid_ShouldFail_TwoSpecificationsThatShareAKey()
    {
        ContentSourceSpecChecks.SpecsValid([CreateSpec(), CreateSpec() with { Url = new Uri("https://olx.uz/events") }]).Should().ContainSingle()
            .Which.Should().StartWith("olx_uz_website: Key: ");
    }

    /// <summary>G6: two specifications that share a platform and a URL fail once, on the URL.</summary>
    [Fact]
    public void SpecsValid_ShouldFail_TwoSpecificationsThatShareAPlatformAndAUrl()
    {
        ContentSourceSpecChecks.SpecsValid([CreateSpec(), CreateSpec() with { Key = new ContentSourceKey("olx_uz_website_copy") }]).Should().ContainSingle()
            .Which.Should().Contain("Url: ").And.Contain("olx_uz_website_copy");
        ContentSourceSpecChecks.SpecsValid([CreateSpec(), CreateSpec(PlatformInstanceType.Telegram) with { Key = new ContentSourceKey("olx_uz_telegram") }]).Should().BeEmpty();
    }

    private static ContentSourceSpec CreateSpec(PlatformInstanceType type = PlatformInstanceType.Other)
    {
        return new()
        {
            Key = new ContentSourceKey("olx_uz_website"),
            ContentPublisherKey = new OrganizationKey("olx_uz"),
            Name = "OLX",
            PlatformInstanceType = type,
            Url = new Uri(type switch
            {
                PlatformInstanceType.Telegram => "https://t.me/olx_uz",
                PlatformInstanceType.Instagram => "https://www.instagram.com/olx_uz/",
                PlatformInstanceType.X => "https://x.com/olx_uz",
                PlatformInstanceType.Facebook => "https://www.facebook.com/olx.uz",
                PlatformInstanceType.WhatsApp => $"https://www.whatsapp.com/channel/{WhatsAppChannelId}",
                PlatformInstanceType.YouTube => "https://www.youtube.com/@olx_uz",
                PlatformInstanceType.Threads => "https://www.threads.com/@olx_uz",
                PlatformInstanceType.TikTok => "https://www.tiktok.com/@olx_uz",
                _ => "https://olx.uz/",
            }),
            ReadMethod = AllowedReadMethods[type][0],
        };
    }

    private static void AssertInvalid(IReadOnlyList<string> failures, string field)
    {
        (field.Length == 0 ? failures : failures.Where(failure => failure.StartsWith(field + ": ", StringComparison.Ordinal)))
            .Should().ContainSingle();
    }
}
