using System.Text.Json;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using WoW.Two.Sdk.Beta.Be.Foundation.Serialization;

namespace Scfd.Tests.Unit.Client;

/// <summary>A typed console wire field reads its own wire values and rejects any other.</summary>
public sealed class WireEnumTests
{
    [Theory]
    [InlineData(typeof(AiOutcome), "schemaInvalid")]
    [InlineData(typeof(AiErrorKind), "rateLimited")]
    public void Read_ShouldRoundTripTheWireValue(Type type, string wire)
    {
        var value = JsonSerializer.Deserialize($"\"{wire}\"", type, JsonOptionsConstants.Default);

        JsonSerializer.Serialize(value, type, JsonOptionsConstants.Default).Should().Be($"\"{wire}\"");
    }

    [Theory]
    [InlineData(typeof(AiOutcome))]
    [InlineData(typeof(AiErrorKind))]
    public void Read_ShouldRejectAnUnknownValue(Type type)
    {
        var read = () => JsonSerializer.Deserialize("\"nope\"", type, JsonOptionsConstants.Default);
        var number = () => JsonSerializer.Deserialize("1", type, JsonOptionsConstants.Default);

        read.Should().Throw<JsonException>();
        number.Should().Throw<JsonException>();
    }
}
