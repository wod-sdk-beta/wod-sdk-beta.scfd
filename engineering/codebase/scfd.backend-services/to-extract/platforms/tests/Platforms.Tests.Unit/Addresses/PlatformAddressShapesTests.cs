using System.Text.RegularExpressions;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Platforms.Addresses.Constants;
using WoD.Sdk.Beta.Be.Platforms.Enums;

namespace Platforms.Tests.Unit.Addresses;

/// <summary>Verifies the address shape of each named platform.</summary>
public sealed class PlatformAddressShapesTests
{
    [Fact]
    public void ByInstanceType_ShouldHoldAShapeForEveryNamedPlatformAndNoneForOther()
    {
        PlatformAddressShapes.ByInstanceType.Keys.Should()
            .BeEquivalentTo(Enum.GetValues<PlatformInstanceType>().Where(type => type != PlatformInstanceType.Other));
    }

    [Theory]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/some_channel", "https://example.com/some_channel")]
    [InlineData(PlatformInstanceType.Telegram, "https://t.me/some_channel", "https://t.me/Some_Channel")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com/some.account/", "https://instagram.com/some.account/")]
    [InlineData(PlatformInstanceType.Instagram, "https://www.instagram.com/some.account/", "https://www.instagram.com/some.account")]
    [InlineData(PlatformInstanceType.X, "https://x.com/some_handle", "https://twitter.com/some_handle")]
    [InlineData(PlatformInstanceType.X, "https://x.com/some_handle", "https://x.com/a_handle_too_long")]
    [InlineData(PlatformInstanceType.Facebook, "https://www.facebook.com/some.page", "https://www.facebook.com/abc")]
    [InlineData(PlatformInstanceType.WhatsApp, "https://www.whatsapp.com/channel/0029VaAbCdEfGhIjKlMnOpQr", "https://www.whatsapp.com/channel/short")]
    [InlineData(PlatformInstanceType.YouTube, "https://www.youtube.com/@some-channel", "https://www.youtube.com/some-channel")]
    [InlineData(PlatformInstanceType.Threads, "https://www.threads.com/@some.account", "https://www.threads.net/@some.account")]
    [InlineData(PlatformInstanceType.TikTok, "https://www.tiktok.com/@some.account", "https://www.tiktok.com/@a")]
    public void ByInstanceType_ShouldMatchOnlyAddressesOfThePlatformsShape(
        PlatformInstanceType platform,
        string valid,
        string invalid)
    {
        var shape = PlatformAddressShapes.ByInstanceType[platform];

        shape.Matches(new Uri(valid)).Should().BeTrue();
        shape.Matches(new Uri(invalid)).Should().BeFalse();
    }

    [Fact]
    public void Describe_ShouldNameTheAddressFormAndTheHandlePattern()
    {
        PlatformAddressShapes.ByInstanceType[PlatformInstanceType.X].Describe()
            .Should().Be("https://x.com/{handle} where the handle matches ^[a-z0-9_]{1,15}\\z");
    }

    /// <summary>G5: a handle with a trailing newline matches no handle pattern.</summary>
    [Theory]
    [InlineData(PlatformAddressShapes.TelegramHandlePattern, "olx_uz")]
    [InlineData(PlatformAddressShapes.InstagramHandlePattern, "olx.uz")]
    [InlineData(PlatformAddressShapes.XHandlePattern, "olx_uz")]
    [InlineData(PlatformAddressShapes.FacebookHandlePattern, "olx.uz")]
    [InlineData(PlatformAddressShapes.WhatsAppHandlePattern, "0029VaAbCdEfGhIjKlMnOp")]
    [InlineData(PlatformAddressShapes.YouTubeHandlePattern, "olx-uz")]
    [InlineData(PlatformAddressShapes.ThreadsHandlePattern, "olx_uz")]
    [InlineData(PlatformAddressShapes.TikTokHandlePattern, "olx.uz")]
    public void HandlePatterns_ShouldRefuseAHandleWithATrailingNewline(string pattern, string handle)
    {
        Regex.IsMatch(handle, pattern).Should().BeTrue();
        Regex.IsMatch(handle + "\n", pattern).Should().BeFalse();
    }
}
