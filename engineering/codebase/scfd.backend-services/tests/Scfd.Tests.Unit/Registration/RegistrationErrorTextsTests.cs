using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace Scfd.Tests.Unit.Registration;

/// <summary>What a registration error says where its argument is a word and not a name.</summary>
public sealed class RegistrationErrorTextsTests
{
    [Theory]
    [InlineData(PlatformInstanceType.Other, "Other")]
    [InlineData(PlatformInstanceType.Telegram, "Telegram")]
    public void ContentSourceAddressTaken_ShouldNameThePlatform(PlatformInstanceType platform, string word)
    {
        var error = RegistrationErrors.ContentSourceAddressTaken(platform, "https://example.uz/");

        error.Message.Should().Be($"The pool already has a {word} content source at 'https://example.uz/'.");
    }
}
