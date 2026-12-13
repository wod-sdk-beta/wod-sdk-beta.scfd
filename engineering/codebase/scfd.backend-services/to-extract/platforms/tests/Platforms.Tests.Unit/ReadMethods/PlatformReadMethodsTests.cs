using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Platforms.ReadMethods;

namespace Platforms.Tests.Unit.ReadMethods;

public sealed class PlatformReadMethodsTests
{
    private const PlatformInstanceType Undefined = (PlatformInstanceType)999;

    private static readonly Dictionary<PlatformInstanceType, ContentSourceReadMethod[]> Declared = new()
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
    public void EveryPlatform_ShouldDeclareAtLeastOneReadMethod()
    {
        foreach (var platform in Enum.GetValues<PlatformInstanceType>())
            PlatformReadMethods.Of(platform).Should().NotBeEmpty($"{platform} must carry [PlatformReadMethods]");
    }

    [Fact]
    public void EveryPlatform_ShouldDeclareEachReadMethodOnce()
    {
        foreach (var platform in Enum.GetValues<PlatformInstanceType>())
            PlatformReadMethods.Of(platform).Should().OnlyHaveUniqueItems($"{platform} lists a read method once");
    }

    [Fact]
    public void Of_ShouldReturnTheReadMethodsEveryPlatformDeclaresInOrder()
    {
        Declared.Keys.Should().BeEquivalentTo(Enum.GetValues<PlatformInstanceType>());

        foreach (var (platform, readMethods) in Declared)
            PlatformReadMethods.Of(platform).Should().Equal(readMethods, $"{platform} declares them in this order");
    }

    [Theory]
    [InlineData(PlatformInstanceType.Other, ContentSourceReadMethod.Page)]
    [InlineData(PlatformInstanceType.Telegram, ContentSourceReadMethod.Page)]
    [InlineData(PlatformInstanceType.Instagram, ContentSourceReadMethod.Api)]
    [InlineData(PlatformInstanceType.TikTok, ContentSourceReadMethod.Page)]
    public void DefaultOf_ShouldReturnTheFirstDeclaredReadMethod(PlatformInstanceType platform, ContentSourceReadMethod expected)
    {
        PlatformReadMethods.DefaultOf(platform).Should().Be(expected);
    }

    [Fact]
    public void Of_ShouldThrowForAPlatformThatIsNoMember()
    {
        var act = () => PlatformReadMethods.Of(Undefined);

        act.Should().Throw<ArgumentException>().WithParameterName("platform");
    }

    [Fact]
    public void DefaultOf_ShouldThrowForAPlatformThatIsNoMember()
    {
        var act = () => PlatformReadMethods.DefaultOf(Undefined);

        act.Should().Throw<ArgumentException>().WithParameterName("platform");
    }
}
