using System.Text.Json.Serialization;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Serialization;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Tests the mapping of an enum to the strings its JSON converter writes.</summary>
public sealed class EnumWireMapTests
{
    [JsonConverter(typeof(JsonStringEnumConverter<SampleChannelType>))]
    private enum SampleChannelType
    {
        [JsonStringEnumMemberName("e-mail")] Email,
        Sms,
    }

    [Theory]
    [InlineData("e-mail", 0)]
    [InlineData("Sms", 1)]
    public void ToTextAndParse_ShouldFollowTheConverter(string wire, int member)
    {
        var value = (SampleChannelType)member;

        EnumWireMap<SampleChannelType>.ToText(value).Should().Be(wire);
        EnumWireMap<SampleChannelType>.Parse(wire).Should().Be(value);
    }

    [Theory]
    [InlineData("Email")]
    [InlineData("sms")]
    public void Parse_ShouldThrow_WhenTheTextIsNotTheWireString(string text) =>
        FluentActions.Invoking(() => EnumWireMap<SampleChannelType>.Parse(text)).Should().Throw<KeyNotFoundException>();
}
