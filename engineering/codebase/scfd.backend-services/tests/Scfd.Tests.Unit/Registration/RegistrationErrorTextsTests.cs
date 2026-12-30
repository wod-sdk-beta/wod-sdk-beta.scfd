using System.Globalization;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Localization;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Registration;

namespace Scfd.Tests.Unit.Registration;

/// <summary>What a registration error says where its argument is a word and not a name.</summary>
public sealed class RegistrationErrorTextsTests
{
    [Theory]
    [InlineData(PlatformInstanceType.Other, "Other", "сайт", "sayt")]
    [InlineData(PlatformInstanceType.Telegram, "Telegram", "Telegram", "Telegram")]
    public void ContentSourceAddressTaken_ShouldNameThePlatformInTheReadersLanguage(
        PlatformInstanceType platform,
        string english,
        string russian,
        string uzbek)
    {
        var error = RegistrationErrors.ContentSourceAddressTaken(platform, "https://example.uz/");

        error.Message.Should().Be($"The pool already has a {english} content source at 'https://example.uz/'.");
        In("ru").Should().Be($"Источник ({russian}) с адресом «https://example.uz/» уже добавлен.");
        In("uz").Should().Be($"«https://example.uz/» manzilli manba ({uzbek}) allaqachon qo'shilgan.");

        string? In(string language)
        {
            var template = RegistrationErrorTexts.ContentSourceAddressTaken.Translations[language];
            MessageTemplateMapper.TryFormat(template, error.Metadata, CultureInfo.GetCultureInfo(language), out var message).Should().BeTrue();
            return message;
        }
    }
}
