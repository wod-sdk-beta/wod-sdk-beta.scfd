using System.Globalization;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Pins the error text: its message, its named arguments, its key and its languages.</summary>
public sealed class ErrorTextTests
{
    private static readonly ErrorText Missing = new("orders.not_found", "The order was not found.", Translations("Заказ не найден.", "Buyurtma topilmadi."));

    private static readonly ErrorText Limit = new("orders.limit", "Order {from} to {to:0.0} of '{name}', at least {from}.",
        Translations("Закажите «{name}» от {from} до {to}.", "«{name}»dan {from} dan {to} gacha buyurtma qiling."));

    [Fact]
    public void ToError_ShouldFillTheDefaultTextByName_WhenTheArgumentsComeInAnotherOrder()
    {
        var error = Limit.ToError(AppErrorType.Conflict, [("name", "tea"), ("to", 2.5m), ("from", 1)]);

        error.Type.Should().Be(AppErrorType.Conflict);
        error.Message.Should().Be("Order 1 to 2.5 of 'tea', at least 1.");
        error.Metadata.Should().BeEquivalentTo(new Dictionary<string, object?>
        {
            ["messageKey"] = "orders.limit",
            ["problemExtensions"] = new Dictionary<string, object?>
            {
                ["messageKey"] = "orders.limit",
                ["params"] = new Dictionary<string, object?> { ["name"] = "tea", ["to"] = 2.5m, ["from"] = 1 },
            },
            ["name"] = "tea",
            ["to"] = 2.5m,
            ["from"] = 1,
        });
    }

    [Fact]
    public void ToError_ShouldNameItsCaller_WhenItIsBuilt()
    {
        Missing.ToError(AppErrorType.NotFound).Origin!.Member.Should().Be(nameof(ToError_ShouldNameItsCaller_WhenItIsBuilt));
        Limit.ToError(AppErrorType.NotFound, [("name", "tea"), ("to", 2), ("from", 1)]).Origin!.Member
            .Should().Be(nameof(ToError_ShouldNameItsCaller_WhenItIsBuilt));
    }

    [Fact]
    public void ToError_ShouldShareItsMetadata_WhenTheTextTakesNoArgument()
    {
        var first = Missing.ToError(AppErrorType.NotFound);

        first.Message.Should().BeSameAs(Missing.Text);
        Missing.ToError(AppErrorType.NotFound).Metadata.Should().BeSameAs(first.Metadata);
    }

    [Fact]
    public void ToError_ShouldReadLikeADictionary_WhenAnArgumentIsNull()
    {
        var metadata = Limit.ToError(AppErrorType.Validation, [("name", null), ("to", 2), ("from", 1)]).Metadata!;

        metadata.Count.Should().Be(5);
        metadata.Should().ContainKey("name").WhoseValue.Should().BeNull();
        metadata.ContainsKey("other").Should().BeFalse();
        metadata.Invoking(entries => entries["other"]).Should().Throw<KeyNotFoundException>();
        metadata.Keys.Should().BeEquivalentTo("messageKey", "problemExtensions", "from", "to", "name");
    }

    [Fact]
    public void ToError_ShouldPutPlainValuesIntoTheBody_WhenAnArgumentIsAnObject()
    {
        var at = new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero);

        var error = Limit.ToError(AppErrorType.Conflict, [("name", Missing), ("to", at), ("from", null)]);

        error.Metadata!["problemExtensions"].Should().BeAssignableTo<IReadOnlyDictionary<string, object?>>().Which["params"].Should()
            .BeEquivalentTo(new Dictionary<string, object?> { ["name"] = Missing.Key, ["to"] = "12/29/2026 10:00:00 +00:00", ["from"] = null });
        Missing.ToError(AppErrorType.NotFound).Metadata!["problemExtensions"].Should()
            .BeEquivalentTo(new Dictionary<string, object?> { ["messageKey"] = Missing.Key }, "a text without arguments sends none");
    }

    [Fact]
    public void WithMessageKey_ShouldCarryTheTextsKeyAndArguments_AndNoNameABodyOrItsHeadersReserve()
    {
        var error = AppErrorFactory.Conflict("Order 'tea' for 1 to 2.");

        var keyed = error.WithMessageKey(Limit.Key, new Dictionary<string, object?>
        {
            ["name"] = "tea", ["to"] = 2, ["from"] = 1, ["wwwAuthenticate"] = "Basic", ["retryAfter"] = "9", ["messageKey"] = "other",
        });

        (keyed.Type, keyed.Message, keyed.MessageKey()).Should().Be((AppErrorType.Conflict, error.Message, Limit.Key));
        keyed.Metadata.Should().BeEquivalentTo(Limit.ToError(AppErrorType.Conflict, [("name", "tea"), ("to", 2), ("from", 1)]).Metadata);
    }

    [Fact]
    public void ToError_ShouldThrow_WhenTheNamesAreNotThoseOfTheText()
    {
        Missing.Invoking(text => text.ToError(AppErrorType.NotFound, [("id", 1)])).Should().Throw<ArgumentException>().WithMessage("*orders.not_found*no argument*");
        Limit.Invoking(text => text.ToError(AppErrorType.NotFound)).Should().Throw<ArgumentException>().WithMessage("*from, to, name*");
        Limit.Invoking(text => text.ToError(AppErrorType.NotFound, [("From", 1), ("to", 2), ("name", "tea")])).Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("Order {}.")]
    [InlineData("Order {count, plural, other {# teas}}.")]
    [InlineData("Order {the tea}.")]
    [InlineData("Order {tea.")]
    [InlineData("Order tea}.")]
    [InlineData("Order {messageKey}.")]
    [InlineData("Wait {retryAfter} seconds.")]
    public void Constructor_ShouldThrow_WhenTheDefaultTextHoldsAnotherBrace(string text)
    {
        var declare = () => new ErrorText("orders.bad", text, Translations("a", "b"));

        declare.Should().Throw<ArgumentException>().WithMessage("*orders.bad*");
    }

    [Theory]
    [InlineData("ru", "Заказ не найден.")]
    [InlineData("ru-KZ", "Заказ не найден.")]
    [InlineData("uz-Latn-UZ", "Buyurtma topilmadi.")]
    [InlineData("de", "The order was not found.")]
    [InlineData("", "The order was not found.")]
    public void ToString_ShouldReadTheCultureOrItsParents_WhenTheTextIsAnArgument(string culture, string expected)
    {
        Missing.ToString(null, CultureInfo.GetCultureInfo(culture)).Should().Be(expected);
    }

    [Fact]
    public void MessageKey_ShouldBeNull_WhenTheErrorNamesNone()
    {
        AppErrorFactory.NotFound().MessageKey().Should().BeNull();
        Missing.ToError(AppErrorType.NotFound).MessageKey().Should().Be("orders.not_found");
    }

    [Fact]
    public void DeclaredErrorTexts_ShouldListTheStaticFields_WhenATypeDeclaresTexts()
    {
        typeof(ErrorTextTests).Assembly.DeclaredErrorTexts().Should().Equal(Limit, Missing);
        typeof(string).Assembly.DeclaredErrorTexts().Should().BeEmpty();
    }

    private static Dictionary<string, string> Translations(string russian, string uzbek) =>
        new(StringComparer.OrdinalIgnoreCase) { ["ru"] = russian, ["uz"] = uzbek };
}
