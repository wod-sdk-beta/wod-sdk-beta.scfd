using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Testing.Errors;

namespace Be.Testing.Enums.Tests.Unit.Errors;

/// <summary>Runs each error text check on a sound text and on a broken one.</summary>
public sealed class ErrorTextChecksTests
{
    private const string Pattern = "^[a-z_]+[.][a-z_]+$";

    private static readonly ErrorText[] Sound =
    [
        Text("orders.not_found", "No order {id}.", "Заказ {id} не найден.", "{id} buyurtma topilmadi."),
        Text("orders.too_many", "Order at most {max} of {name}.",
            "Закажите не больше {max, plural, one {# пачки {name}} few {# пачек} many {# пачек} other {{name}}}, {name}.", "Ko'pi bilan {max} ta {name}."),
    ];

    [Fact]
    public void Checks_ShouldFindNothing_WhenTheTextsAreSound()
    {
        ErrorTextChecks.Keys(Sound, Pattern).Should().BeEmpty();
        ErrorTextChecks.Languages(Sound, ["ru", "uz"]).Should().BeEmpty();
        ErrorTextChecks.Arguments(Sound).Should().BeEmpty();
        ErrorTextChecks.Plurals(Sound).Should().BeEmpty();
        ErrorTextChecks.Rendering(Sound).Should().BeEmpty();
    }

    [Fact]
    public void Keys_ShouldNameTheKey_WhenItRepeatsOrBreaksThePattern()
    {
        ErrorText[] texts = [Sound[0], Text("orders.not_found", "Gone.", "Нет.", "Yo'q."), Text("OrderGone", "Gone.", "Нет.", "Yo'q.")];

        ErrorTextChecks.Keys(texts, Pattern).Should().HaveCount(2)
            .And.Contain(failure => failure.Contains("orders.not_found")).And.Contain(failure => failure.Contains("OrderGone"));
    }

    [Fact]
    public void Languages_ShouldNameTheLanguage_WhenItIsMissingBlankOrUnknown()
    {
        ErrorText[] texts = [Text("orders.gone", "Gone.", " ", "Yo'q.")];

        ErrorTextChecks.Languages(texts, ["ru", "de"]).Should().Equal(
            "Write 'orders.gone' in 'ru'.", "Write 'orders.gone' in 'de'.",
            "Remove the language 'uz' from 'orders.gone': the package does not answer in it.");
    }

    [Theory]
    [InlineData("Заказ не найден.")]
    [InlineData("Заказ {number} не найден.")]
    [InlineData("Заказ {id} {name} не найден.")]
    public void Arguments_ShouldNameTheLanguage_WhenItsArgumentsDiffer(string russian)
    {
        ErrorTextChecks.Arguments([Text("orders.gone", "No order {id}.", russian, "{id} yo'q.")]).Should().ContainSingle().Which.Should().Contain("(ru)");
    }

    [Fact]
    public void Plurals_ShouldNameTheForm_WhenTheLanguageNeedsIt()
    {
        ErrorTextChecks.Plurals([Text("orders.gone", "{max} orders.", "{max, plural, one {# заказ} other {# заказа}}", "{max, plural, one {bitta} other {# ta}}")])
            .Should().HaveCount(2).And.OnlyContain(failure => failure.Contains("(ru)"))
            .And.Contain(failure => failure.Contains("'few'")).And.Contain(failure => failure.Contains("'many'"));
    }

    [Fact]
    public void Rendering_ShouldNameTheLanguage_WhenTheMapperCannotFillIt()
    {
        ErrorTextChecks.Rendering([Text("orders.gone", "No order {id}.", "Заказ {number} не найден.", "{id} yo'q.")])
            .Should().ContainSingle().Which.Should().Contain("(ru)");
    }

    private static ErrorText Text(
        string key,
        string text,
        string russian,
        string uzbek) =>
        new(key, text, new Dictionary<string, string> { ["ru"] = russian, ["uz"] = uzbek });
}
