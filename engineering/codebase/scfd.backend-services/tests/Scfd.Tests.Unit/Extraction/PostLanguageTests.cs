using AwesomeAssertions;
using Scfd.Tests.Unit.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;

namespace Scfd.Tests.Unit.Extraction;

/// <summary>A post's language is the language of its words; the page's locale decides only when they say nothing.</summary>
public sealed class PostLanguageTests
{
    [Theory]
    [InlineData("2 xonali kvartira ijaraga beriladi, narxi 400", "uz", "Latn")]
    [InlineData("Koʻrgazma shanba kuni ochiladi", "uz", "Latn")]
    [InlineData("Ўқув маркази очилди, ҳамма таклиф қилинади", "uz", "Cyrl")]
    [InlineData("Янги уй сотилади, нархи келишилади", "uz", "Cyrl")]
    [InlineData("Продаётся тёплый дом, торг при осмотре", "ru", "Cyrl")]
    [InlineData("Квартира на первом этаже, всё есть", "ru", "Cyrl")]
    [InlineData("Sofa for sale, with free delivery", "en", "Latn")]
    [InlineData("Designers show their collections. Entry by registration.", "en", "Latn")]
    public void Language_ShouldFollowTheWords_WhateverThePageClaims(
        string text,
        string code,
        string script)
    {
        foreach (var locale in new[] { "ru", "uz", "en", null })
        {
            var (language, isFromLocale) = ExtractionRules.Language(text, locale);

            language.Code.Should().Be(code, "the page claims {0}", locale);
            language.Script.Should().Be(script);
            language.Confidence.Should().Be(locale == code ? 1 : 0.8, "a page that agrees adds to the words");
            isFromLocale.Should().BeFalse();
        }
    }

    [Theory]
    [InlineData("Новые кроссовки New Balance и футболка O'STIN, всё в отличном состоянии")]
    [InlineData("Телевизор Samsung Smart TV UE55AU7100, пульт и коробка в комплекте, Wi-Fi")]
    [InlineData("Куртка The North Face, размер M")]
    [InlineData("Монитор LG 27GP850 VA 165Hz")]
    [InlineData("Сдаётся 2-комнатная квартира рядом с метро, ЖК Sunny Park Yog'du, Demo Town Mall, Alpha One Plus")]
    public void Language_ShouldStayRussian_BesideBrandsNamesAndModelNumbers(string text)
    {
        ExtractionRules.Language(text, "ru").Language.Code.Should().Be("ru");
        // Without a page claim a text with no known word stays und, never a language its names suggest.
        ExtractionRules.Language(text, null).Language.Code.Should().BeOneOf("ru", "und");
    }

    [Theory]
    [InlineData("Doors open nine o'clock, live jazz night, free entry")]
    [InlineData("Live music tonight, O'Reilly pub, jazz night")]
    [InlineData("Quiz night from 7 o'clock to 9 o'clock")]
    public void Language_ShouldNotCallATextUzbek_ForOneApostrophe(string text)
    {
        ExtractionRules.Language(text, "en").Language.Code.Should().Be("en");
        ExtractionRules.Language(text, null).Language.Code.Should().NotBe("uz");
    }

    [Theory]
    [InlineData("O'quv markazi, tajribali o'qituvchilar")]
    [InlineData("O'yinchoqlar sotiladi")]
    [InlineData("G'isht zavodi, 1 dona 900 so'm")]
    public void Language_ShouldBeUzbek_ForWordsThatOpenWithAnUzbekLetter(string text)
    {
        ExtractionRules.Language(text, "ru").Language.Code.Should().Be("uz");
    }

    [Theory]
    [InlineData("Kvartira ijaraga beriladi, hamma sharoitlari bor, oila uchun. Сдаётся без посредников, звоните!", "uz", "Latn")]
    [InlineData("Сдаётся уютная квартира в центре, всё есть, звоните нам. Ijaraga beriladi, hamma sharoiti bilan", "ru", "Cyrl")]
    [InlineData("Продаётся превосходная трёхкомнатная квартира, состояние великолепное, расположена рядом с метрополитеном. "
        + "Uy sotiladi, narxi kelishiladi, holati yaxshi, manzil shahar tumani, yangi qulay.", "uz", "Latn")]
    public void Language_ShouldTakeTheOneWithMoreWords_AndMarkAMixedText(
        string text,
        string code,
        string script)
    {
        var language = ExtractionRules.Language(text, null).Language;

        language.Code.Should().Be(code);
        language.Script.Should().Be(script, "it is the script of the words that gave the code");
        language.IsMixed.Should().BeTrue();
    }

    [Theory]
    [InlineData("iPhone 13 Pro 256", "ru", "ru")]
    [InlineData("iPhone 13 Pro 256", "uz-Latn", "uz")]
    [InlineData("The North Face", "ru-RU", "ru")]
    [InlineData("Dog's bed XL", "ru", "ru")]
    public void Language_ShouldTakeThePageLocaleWithLessConfidence_WhenTheWordsSayNothing(
        string text,
        string locale,
        string code)
    {
        var (language, isFromLocale) = ExtractionRules.Language(text, locale);

        language.Code.Should().Be(code);
        language.Confidence.Should().BeLessThan(0.8);
        language.IsMixed.Should().BeFalse();
        isFromLocale.Should().BeTrue();
    }

    [Theory]
    [InlineData("iPhone 13 Pro 256", null, "und")]
    [InlineData("Диван угловой", null, "ru")]
    [InlineData("Диван угловой", "en", "ru")]
    public void Language_ShouldReadOnlyTheScript_WithoutWordsOrAPageThatCanClaimIt(
        string text,
        string? locale,
        string code)
    {
        var (language, isFromLocale) = ExtractionRules.Language(text, locale);

        language.Code.Should().Be(code);
        isFromLocale.Should().BeFalse();
    }

    [Theory]
    [InlineData("Ikki xonali uy sotiladi", "uz", ExtractionTierLevel.Rules)]
    [InlineData("iPhone 13 Pro 256", "ru", ExtractionTierLevel.Deterministic)]
    public async Task Extract_ShouldNameWhoDecidedTheLanguage(
        string title,
        string code,
        ExtractionTierLevel tier)
    {
        var read = await new PageCaptureReader().ReadAsync(CaptureReaderTests.Document(
            $"""<html lang="ru"><main><h1>{title}</h1></main></html>""", "https://market.example.uz/ad/1"));

        var post = (await new RulesPostExtractor().ExtractAsync(read.Data().Captures[0], new())).Data();

        post.Language!.Code.Should().Be(code);
        post.FieldSources["language"].TierLevel.Should().Be(tier);
    }
}
