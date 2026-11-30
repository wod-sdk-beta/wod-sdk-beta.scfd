using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;

namespace Scfd.Tests.Unit.Extraction;

/// <summary>Pins the shared listing currency map, conventional units (у.е.) included.</summary>
public sealed class ListingFieldInputCurrencyTests
{
    [Theory]
    [InlineData("у.е.", "USD")]
    [InlineData("у.е", "USD")]
    [InlineData("у. е.", "USD")]
    [InlineData("уе", "USD")]
    [InlineData("У.Е.", "USD")]
    [InlineData("y.e.", "USD")]
    [InlineData("UE", "USD")]
    [InlineData("UYE", "USD")]
    [InlineData("$", "USD")]
    [InlineData("usd", "USD")]
    [InlineData("сум", "UZS")]
    [InlineData("сум.", "UZS")]
    [InlineData("so‘m", "UZS")]
    [InlineData("som", "UZS")]
    [InlineData("€", "EUR")]
    [InlineData("₽", "RUB")]
    [InlineData("₸", "KZT")]
    public void Currency_ShouldReadCodesSignsAndConventionalUnits(string raw, string expected)
    {
        ListingFieldInput.Currency(raw).Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("gbp")]
    [InlineData("уезд")]
    [InlineData("y.e.s")]
    [InlineData("ye olde")]
    public void Currency_ShouldLeaveUnknownUnitsUnresolved(string? raw)
    {
        ListingFieldInput.Currency(raw).Should().BeNull();
    }
}
