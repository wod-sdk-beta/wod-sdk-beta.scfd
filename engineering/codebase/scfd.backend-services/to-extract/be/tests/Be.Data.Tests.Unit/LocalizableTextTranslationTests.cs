using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Web.ErrorTranslation;

namespace Be.Data.Tests.Unit;

/// <summary>Pins what a kept sentence says to each reader, and when it stays as it was written.</summary>
public sealed class LocalizableTextTranslationTests
{
    private static readonly ErrorText CupLimit = new("cups.limit", "Take at most {max} cups.", new Dictionary<string, string>
    {
        ["ru"] = "Возьмите не больше {max, plural, one {# чашки} few {# чашек} many {# чашек} other {# чашки}}.",
        ["uz"] = "Ko'pi bilan {max} piyola oling.",
    });

    private static readonly ErrorText CupRefused = new("cups.refused", "No cup for {name}: {reason}", new Dictionary<string, string>
    {
        ["ru"] = "Чашки для «{name}» нет: {reason}",
        ["uz"] = "«{name}» uchun piyola yo'q: {reason}",
    });

    private static readonly LocalizableText Refused = CupRefused.ToText([("name", "Ann"), ("reason", CupLimit.ToText([("max", 21)]))]);

    [Theory]
    [InlineData("ru", "Чашки для «Ann» нет: Возьмите не больше 21 чашки.")]
    [InlineData("uz-UZ", "«Ann» uchun piyola yo'q: Ko'pi bilan 21 piyola oling.")]
    [InlineData("en", "No cup for Ann: Take at most 21 cups.")]
    [InlineData("de", "No cup for Ann: Take at most 21 cups.")]
    public void Translate_ShouldSayTheSentenceAndTheOneInsideIt_InTheRequestsLanguage(string language, string expected)
    {
        using var services = Services();

        Say(services, language, Refused).Should().Be(expected);
    }

    [Fact]
    public void Translate_ShouldKeepTheTextAsWritten_WhenNoDeclarationStandsBehindIt()
    {
        using var services = Services();

        Say(services, "ru", new LocalizableText("Provider said no.")).Should().Be("Provider said no.");
        Say(services, "ru", new LocalizableText("Gone.", "cups.gone", null)).Should().Be("Gone.", "the code no longer has this key");
        Say(services, "ru", new LocalizableText("Take cups.", CupLimit.Key, null)).Should().Be("Take cups.", "the text takes an argument the store does not have");
        Say(services, "ru", new LocalizableText("Take cups.", CupLimit.Key, new Dictionary<string, object?> { ["max"] = "many" }))
            .Should().Be("Take cups.", "a plural form cannot count a word");
    }

    [Fact]
    public void Translate_ShouldKeepTheWholeText_WhenTheSentenceInsideHasNoText()
    {
        using var services = Services();
        var gone = new LocalizableText("No cup for Ann: Gone.", CupRefused.Key,
            new Dictionary<string, object?> { ["name"] = "Ann", ["reason"] = new LocalizableText(string.Empty, "cups.gone", null) });

        Say(services, "ru", gone).Should().Be("No cup for Ann: Gone.", "half a sentence in each language reads worse than one language");
        Say(services, "ru", CupRefused.ToText([("name", "Ann"), ("reason", new LocalizableText("closed"))]))
            .Should().Be("Чашки для «Ann» нет: closed", "a text from outside has one language");
    }

    [Fact]
    public void Translate_ShouldFollowTheHostsConfiguration()
    {
        using var overridden = Services(translation => translation.Messages["ru"] = new Dictionary<string, string> { [CupLimit.Key] = "Хватит {max}." });
        using var disabled = Services(translation => translation.Enabled = false);
        using var pseudo = Services(translation => translation.PseudoLocalization = true);

        Say(overridden, "ru", Refused).Should().Be("Чашки для «Ann» нет: Хватит 21.");
        Say(disabled, "ru", Refused).Should().Be(Refused.Text);
        Say(pseudo, "ru", CupRefused.ToText([("name", "Ann"), ("reason", new LocalizableText(string.Empty, "cups.gone", null))]))
            .Should().NotContain("\0", "the mark of a missing text never leaves");
    }

    [Fact]
    public void AddLocalizableTexts_ShouldSayTheSentenceInAControllersJson_OnlyWhileARequestReadsIt()
    {
        using var services = Services();
        var json = services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        var accessor = services.GetRequiredService<IHttpContextAccessor>();
        var sentence = CupLimit.ToText([("max", 2)]);

        JsonSerializer.Deserialize<string>(JsonSerializer.Serialize(sentence, json)).Should().Be("Take at most 2 cups.");

        accessor.HttpContext = Request("ru");
        JsonSerializer.Deserialize<string>(JsonSerializer.Serialize(sentence, json)).Should().Be("Возьмите не больше 2 чашек.");
        accessor.HttpContext = Request("uz");
        JsonSerializer.Deserialize<string>(JsonSerializer.Serialize(sentence, json)).Should().Be("Ko'pi bilan 2 piyola oling.", "nothing keeps the first answer");
    }

    private static string Say(
        ServiceProvider services,
        string language,
        LocalizableText sentence) =>
        services.GetRequiredService<IErrorTranslationService>().Translate(Request(language), sentence);

    private static ServiceProvider Services(Action<ValidationTranslationOptions>? configure = null) => new ServiceCollection()
        .AddErrorTexts(typeof(LocalizableTextTranslationTests).Assembly)
        .AddLocalizableTexts()
        .ConfigureValidation(options =>
        {
            options.Translation.Enabled = true;
            configure?.Invoke(options.Translation);
        })
        .BuildServiceProvider();

    private static DefaultHttpContext Request(string language)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers.AcceptLanguage = language;
        return context;
    }
}
