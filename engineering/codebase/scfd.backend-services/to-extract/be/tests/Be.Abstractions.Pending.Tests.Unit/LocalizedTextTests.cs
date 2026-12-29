using System.Globalization;
using System.Text.Json;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Localization;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Pins the localized text and document: the reader's language, the fallback and the wire form.</summary>
public sealed class LocalizedTextTests
{
    private static readonly LocalizedText Tea = Text("Tea", ("ru", "Чай"), ("uz", "Choy"));

    [Theory]
    [InlineData(null, "Tea")]
    [InlineData("", "Tea")]
    [InlineData("en", "Tea")]
    [InlineData("de-AT", "Tea")]
    [InlineData("ru", "Чай")]
    [InlineData("ru-KZ", "Чай")]
    [InlineData("uz-Cyrl", "Choy")]
    [InlineData("uz-Latn-UZ", "Choy")]
    public void In_ShouldReturnTheNearestLanguageOfTheReader_ElseTheDefaultText(string? culture, string expected) =>
        Tea.In(culture is null ? null : CultureInfo.GetCultureInfo(culture)).Should().Be(expected);

    [Fact]
    public void In_ShouldPreferTheReadersScript_WhenTheTextHasIt() =>
        Text("Tea", ("uz", "Choy"), ("uz-Cyrl", "Чой")).In(CultureInfo.GetCultureInfo("uz-Cyrl-UZ")).Should().Be("Чой");

    [Fact]
    public void PlainText_ShouldConvertToOneWithoutTranslations_AndNoneStayNone()
    {
        LocalizedText text = "Tea";
        LocalizedText? none = (string?)null;

        text.Translations.Should().BeEmpty();
        text.In(CultureInfo.GetCultureInfo("ru")).Should().Be("Tea");
        none.Should().BeNull();
    }

    [Theory]
    [InlineData("RU")]
    [InlineData("ru_RU")]
    [InlineData("russian")]
    [InlineData("uz-cyrl")]
    [InlineData("ru\n")]
    [InlineData("")]
    public void Declaration_ShouldRefuseALanguage_WhenItsFormIsWrong(string language) =>
        FluentActions.Invoking(() => Text("Tea", (language, "Чай"))).Should().Throw<ArgumentException>().WithParameterName("translations");

    [Fact]
    public void Declaration_ShouldRefuseATranslation_WhenItIsBlank() =>
        FluentActions.Invoking(() => Text("Tea", ("ru", " "))).Should().Throw<ArgumentException>().WithMessage("*'Tea'*'ru'*");

    [Fact]
    public void Equality_ShouldCompareTheTextAndEveryTranslation()
    {
        var same = Text("Tea", ("uz", "Choy"), ("ru", "Чай"));

        same.Should().Be(Tea);
        same.GetHashCode().Should().Be(Tea.GetHashCode());
        Tea.Should().NotBe(Text("Tea", ("ru", "Чай"))).And.NotBe(Text("Tea", ("ru", "Чай"), ("uz", "Чой"))).And.NotBe((LocalizedText)"Tea");
        Tea.ToString().Should().Be("Tea");
    }

    [Fact]
    public void Json_ShouldHoldTheDefaultTextAlone_WhenNoReaderIsKnown()
    {
        var json = JsonSerializer.Serialize(new Cup(Tea, null));

        json.Should().Be("""{"Kind":"Tea","Note":null}""", "a stored document and a client see one plain string");
        JsonSerializer.Deserialize<Cup>(json).Should().Be(new Cup("Tea", null));
        FluentActions.Invoking(() => JsonSerializer.Deserialize<Cup>("""{"Kind":{"ru":"Чай"}}""")).Should().Throw<JsonException>();
    }

    [Theory]
    [InlineData("ru", "Чай")]
    [InlineData(null, "Tea")]
    public void Json_ShouldHoldTheReadersText_WhenTheConverterKnowsTheReader(string? culture, string expected)
    {
        var reader = culture is null ? null : CultureInfo.GetCultureInfo(culture);
        var options = new JsonSerializerOptions { Converters = { new LocalizedTextJsonConverter(() => reader), new LocalizedJsonConverter(() => reader) } };
        var schema = new LocalizedJson(language => JsonSerializer.SerializeToElement(new { type = "string", title = Tea.In(language) }));

        using var read = JsonDocument.Parse(JsonSerializer.Serialize(new { kind = Tea, schema }, options));

        read.RootElement.GetProperty("kind").GetString().Should().Be(expected);
        read.RootElement.GetProperty("schema").GetProperty("title").GetString().Should().Be(expected);
        read.RootElement.GetProperty("schema").GetProperty("type").GetString().Should().Be("string");
    }

    [Fact]
    public void JsonDocument_ShouldReadTheSameInEveryLanguage_WhenItIsPlain()
    {
        LocalizedJson plain = JsonSerializer.SerializeToElement(new { type = "string" });

        plain.In(CultureInfo.GetCultureInfo("ru")).GetRawText().Should().Be("""{"type":"string"}""");
        JsonSerializer.Serialize(plain).Should().Be("""{"type":"string"}""");
        JsonSerializer.Deserialize<LocalizedJson>("""{"type":"string"}""")!.In(null).GetRawText().Should().Be("""{"type":"string"}""");
    }

    private static LocalizedText Text(string text, params (string Language, string Text)[] translations) =>
        new(text, translations.ToDictionary(translation => translation.Language, translation => translation.Text));

    private sealed record Cup(LocalizedText Kind, LocalizedText? Note);
}
