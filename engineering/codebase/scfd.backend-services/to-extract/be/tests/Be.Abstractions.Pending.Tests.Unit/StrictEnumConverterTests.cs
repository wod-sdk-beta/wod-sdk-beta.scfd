using System.Text.Json;
using System.Text.Json.Serialization;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Naming;
using WoD.Sdk.Beta.Be.Foundation.Serialization.Converters;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Tests the strict enum converters: one name in one casing, and the store's snake_case names.</summary>
public sealed class StrictEnumConverterTests
{
    private enum Spelled { V2, Sha256, OAuth2Token, HTTPServer, Snake_Case }

    [Fact]
    public void SnakeCase_ShouldWriteAndReadTheStoredText_WhenTheNameHoldsADigitAnAbbreviationOrAnUnderscore()
    {
        var options = new JsonSerializerOptions { Converters = { new SnakeCaseEnumConverter<Spelled>() } };

        foreach (var value in Enum.GetValues<Spelled>())
        {
            string wire = $"\"{SnakeCaseEnum<Spelled>.ToText(value)}\"";

            JsonSerializer.Serialize(value, options).Should().Be(wire);
            JsonSerializer.Deserialize<Spelled>(wire, options).Should().Be(value);
        }
    }

    [Theory]
    [InlineData("\"monday,tuesday\"")]
    [InlineData("\"monday, tuesday\"")]
    [InlineData("\"1,2\"")]
    [InlineData("1")]
    public void Read_ShouldRejectSeveralNamesAndNumbers(string json)
    {
        var options = new JsonSerializerOptions { Converters = { new StrictEnumConverter(JsonNamingPolicy.CamelCase) } };

        FluentActions.Invoking(() => JsonSerializer.Deserialize<DayOfWeek?>(json, options)).Should().Throw<JsonException>();
    }

    [Fact]
    public void Read_ShouldKeepCombiningAFlagsEnum()
    {
        var options = new JsonSerializerOptions { Converters = { new StrictEnumConverter(JsonNamingPolicy.CamelCase) } };

        JsonSerializer.Deserialize<AttributeTargets>("\"class, struct\"", options)
            .Should().Be(AttributeTargets.Class | AttributeTargets.Struct);
    }

    [Fact]
    public void ReadCopy_ShouldReadStrictly_AndLeaveTheSourceOptionsAsTheyAre()
    {
        var written = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

        var read = StrictEnumConverter.ReadCopy(written);

        FluentActions.Invoking(() => JsonSerializer.Deserialize<DayOfWeek>("1", read)).Should().Throw<JsonException>();
        JsonSerializer.Deserialize<DayOfWeek>("\"monday\"", read).Should().Be(DayOfWeek.Monday);
        JsonSerializer.Deserialize<DayOfWeek>("1", written).Should().Be(DayOfWeek.Monday);
    }
}
