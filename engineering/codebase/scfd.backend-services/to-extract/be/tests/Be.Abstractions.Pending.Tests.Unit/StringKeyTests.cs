using System.Text.Json;
using System.Text.Json.Serialization;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;

namespace Be.Abstractions.Pending.Tests.Unit;

/// <summary>Pins the typed string key: the validity check and the plain JSON string form.</summary>
public sealed class StringKeyTests
{
    [JsonConverter(typeof(StringKeyJsonConverter<ShelfKey>))]
    private readonly record struct ShelfKey(string Value) : IStringKey<ShelfKey>
    {
        public const string Pattern = "^[a-z]+(_[a-z]+)*$";
        public const int MaxLength = 12;

        static string IStringKey<ShelfKey>.Pattern => Pattern;

        static int IStringKey<ShelfKey>.MaxLength => MaxLength;

        static ShelfKey IStringKey<ShelfKey>.Create(string value)
        {
            return new(value);
        }
    }

    private readonly record struct DrawerKey(string Value) : IStringKey<DrawerKey>
    {
        static string IStringKey<DrawerKey>.Pattern => "^[0-9]+$";

        static int IStringKey<DrawerKey>.MaxLength => 3;

        static DrawerKey IStringKey<DrawerKey>.Create(string value)
        {
            return new(value);
        }
    }

    private sealed record Holder(ShelfKey Key);

    [Theory]
    [InlineData("a")]
    [InlineData("olx")]
    [InlineData("olx_uz")]
    [InlineData("olx_uz_site")]
    [InlineData("abcdefghijkl")]
    public void IsValid_ShouldReturnTrue_WhenTextMatchesThePatternAndFitsTheLength(string text)
    {
        StringKeys.IsValid<ShelfKey>(text).Should().BeTrue();
    }

    [Theory]
    [InlineData("Olx")]
    [InlineData("olx uz")]
    [InlineData("olx-uz")]
    [InlineData("olx__uz")]
    [InlineData("_olx")]
    [InlineData("olx_")]
    [InlineData("olx1")]
    public void IsValid_ShouldReturnFalse_WhenTextBreaksThePattern(string text)
    {
        StringKeys.IsValid<ShelfKey>(text).Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void IsValid_ShouldReturnFalse_WhenTextIsNullOrEmpty(string? text)
    {
        StringKeys.IsValid<ShelfKey>(text).Should().BeFalse();
    }

    [Fact]
    public void IsValid_ShouldRejectOneCharacterMore_WhenTextIsAtTheMaximumLength()
    {
        StringKeys.IsValid<ShelfKey>(new string('a', ShelfKey.MaxLength)).Should().BeTrue();
        StringKeys.IsValid<ShelfKey>(new string('a', ShelfKey.MaxLength + 1)).Should().BeFalse();
    }

    [Fact]
    public void IsValid_ShouldApplyThePatternAndLengthOfEachKeyType()
    {
        StringKeys.IsValid<DrawerKey>("123").Should().BeTrue();
        StringKeys.IsValid<DrawerKey>("1234").Should().BeFalse();
        StringKeys.IsValid<DrawerKey>("abc").Should().BeFalse();
        StringKeys.IsValid<ShelfKey>("abc").Should().BeTrue();
        StringKeys.IsValid<ShelfKey>("123").Should().BeFalse();
    }

    [Fact]
    public void Serialize_ShouldWriteTheKeyAsAPlainString()
    {
        JsonSerializer.Serialize(new ShelfKey("olx_uz")).Should().Be("\"olx_uz\"");
        JsonSerializer.Serialize(new Holder(new ShelfKey("olx_uz"))).Should().Be("{\"Key\":\"olx_uz\"}");
    }

    [Fact]
    public void Deserialize_ShouldReturnTheSameKey_WhenTheJsonIsAPlainString()
    {
        var key = JsonSerializer.Deserialize<ShelfKey>("\"olx_uz\"");

        key.Should().Be(new ShelfKey("olx_uz"));
        JsonSerializer.Deserialize<Holder>("{\"Key\":\"olx_uz\"}")!.Key.Should().Be(new ShelfKey("olx_uz"));
    }

    [Fact]
    public void Serialize_ShouldRoundTripTheKey()
    {
        var holder = new Holder(new ShelfKey("olx_uz_site"));

        JsonSerializer.Deserialize<Holder>(JsonSerializer.Serialize(holder)).Should().Be(holder);
    }

    [Fact]
    public void Deserialize_ShouldAcceptWithoutChecking_WhenTheTextIsInvalid()
    {
        JsonSerializer.Deserialize<ShelfKey>("\"Not A Key\"").Value.Should().Be("Not A Key");
    }

    [Theory]
    [InlineData("42")]
    [InlineData("true")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{\"Value\":\"olx\"}")]
    public void Deserialize_ShouldThrow_WhenTheTokenIsNotAString(string json)
    {
        var read = () => JsonSerializer.Deserialize<ShelfKey>(json);

        read.Should().Throw<JsonException>();
    }

    [Fact]
    public void Deserialize_ShouldThrow_WhenANestedKeyTokenIsNotAString()
    {
        var read = () => JsonSerializer.Deserialize<Holder>("{\"Key\":7}");

        read.Should().Throw<JsonException>();
    }
}
