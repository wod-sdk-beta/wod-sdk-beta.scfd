using System.Text.Json;
using System.Text.Json.Serialization;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Serialization.Converters;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Serialization;

namespace Scfd.Tests.Unit.Serialization;

/// <summary>SCFD's own enum converters read one member name, never several.</summary>
public sealed class StrictEnumConverterTests
{
    public static TheoryData<string> Converters => new() { "kebab", "snake", "pascal", "camel", "subjects" };

    [Theory]
    [MemberData(nameof(Converters))]
    public void Read_ShouldRejectCommaCombinedNamesAndNumbers(string converter)
    {
        var options = Options(converter);
        string monday = JsonSerializer.Serialize(DayOfWeek.Monday, options).Trim('"');
        string tuesday = JsonSerializer.Serialize(DayOfWeek.Tuesday, options).Trim('"');

        JsonSerializer.Deserialize<DayOfWeek>($"\"{monday}\"", options).Should().Be(DayOfWeek.Monday);

        foreach (var json in new[] { $"\"{monday},{tuesday}\"", $"\"{monday}, {tuesday}\"", "1", "\"1,2\"" })
        {
            var read = () => JsonSerializer.Deserialize<DayOfWeek?>(json, options);

            read.Should().Throw<JsonException>(json);
        }

        var key = () => JsonSerializer.Deserialize<Dictionary<DayOfWeek, int>>($"{{\"{monday},{tuesday}\":1}}", options);

        key.Should().Throw<JsonException>();
    }

    [Fact]
    public void Read_ShouldKeepCombiningAFlagsEnum()
    {
        var options = new JsonSerializerOptions { Converters = { new StrictEnumConverter(JsonNamingPolicy.CamelCase) } };

        JsonSerializer.Deserialize<AttributeTargets>("\"class, struct\"", options)
            .Should().Be(AttributeTargets.Class | AttributeTargets.Struct);
    }

    [Theory]
    [InlineData("""{"property":{"type":"apartment,house"}}""", true)]
    [InlineData("""{"offers":[{"transactionType":"sale"},{"PeriodType":"month,year"}]}""", true)]
    [InlineData("""{"property":{"type":1}}""", true)]
    [InlineData("""{"offers":[{"transactionType":"sale"},{"PeriodType":0}]}""", true)]
    [InlineData("""{"qualityFlags":["one,two"],"offers":[{"price":{"amount":1}}]}""", false)]
    [InlineData("""{"property":{"type":"apartment"},"unit":{"rooms":2},"place":{"latitude":41.3}}""", false)]
    public void HasCombinedOrNumericEnumValue_ShouldLookOnlyAtEnumFields(string json, bool refused)
    {
        ListingProjection.HasCombinedOrNumericEnumValue(JsonSerializer.Deserialize<JsonElement>(json)).Should().Be(refused);
    }

    private static JsonSerializerOptions Options(string converter)
    {
        return converter switch
        {
            "subjects" => SubjectJson.Options,
            _ => new JsonSerializerOptions
            {
                Converters =
                {
                    converter switch
                    {
                        "kebab" => new KebabCaseEnumConverter<DayOfWeek>(),
                        "snake" => new SnakeCaseEnumConverter<DayOfWeek>(),
                        "pascal" => new PascalCaseEnumConverter<DayOfWeek>(),
                        _ => (System.Text.Json.Serialization.JsonConverter)new StrictEnumConverter(JsonNamingPolicy.CamelCase),
                    },
                },
            },
        };
    }
}
