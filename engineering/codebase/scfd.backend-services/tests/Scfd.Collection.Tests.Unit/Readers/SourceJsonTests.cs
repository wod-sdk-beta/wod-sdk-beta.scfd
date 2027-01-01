using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;

namespace Scfd.Collection.Tests.Unit.Readers;

/// <summary>Pins what the shared readers of a source's JSON and numbers give for each shape a source sends.</summary>
public sealed class SourceJsonTests
{
    [Theory]
    [InlineData("""{"a":" flat "}""", "flat", "flat", " flat ")]
    [InlineData("""{"a":"  "}""", null, null, "  ")]
    [InlineData("""{"a":12.50}""", "12.50", "12.50", null)]
    [InlineData("""{"a":true}""", null, "true", null)]
    [InlineData("""{"a":null}""", null, null, null)]
    [InlineData("""{"a":["x"]}""", null, null, null)]
    [InlineData("""["a"]""", null, null, null)]
    [InlineData("not json", null, null, null)]
    public void Text_ShouldFollowTheKindTheSourceSent(
        string json,
        string? textOrNumber,
        string? scalar,
        string? written)
    {
        var root = SourceJson.Parse(json);

        SourceJson.TextOrNumber(root, "a").Should().Be(textOrNumber);
        SourceJson.Scalar(root, "a").Should().Be(scalar);
        SourceJson.String(root, "a").Should().Be(written);
    }

    [Theory]
    [InlineData("""{"a":" 12.5 "}""", "12.5", null)]
    [InlineData("""{"a":"-3"}""", "-3", -3L)]
    [InlineData("""{"a":1e3}""", "1000", null)]
    [InlineData("""{"a":"12,5"}""", null, null)]
    [InlineData("""{"a":true}""", null, null)]
    public void Numbers_ShouldReadADecimalPointAndNoGrouping(
        string json,
        string? number,
        long? integer)
    {
        var root = SourceJson.Parse(json);

        SourceJson.Number(root, "a").Should().Be(number is null ? null : decimal.Parse(number, System.Globalization.CultureInfo.InvariantCulture));
        SourceJson.Integer(root, "a").Should().Be(integer);
    }

    [Theory]
    [InlineData("""{"a":false}""", false)]
    [InlineData("""{"a":"false"}""", null)]
    public void Boolean_ShouldReadOnlyAJsonBoolean(string json, bool? expected)
    {
        SourceJson.Boolean(SourceJson.Parse(json), "a").Should().Be(expected);
    }

    [Fact]
    public void Items_ShouldBeNone_ForAValueThatIsNoArray()
    {
        var root = SourceJson.Parse("""{"a":[1,2],"b":1}""");

        SourceJson.Items(SourceJson.Property(root, "a")).Should().HaveCount(2);
        SourceJson.Items(SourceJson.Property(root, "b")).Should().BeEmpty();
        SourceJson.Items(SourceJson.Property(root, "c")).Should().BeEmpty();
    }

    [Theory]
    [InlineData(" 45,5 ", "45.5", null)]
    [InlineData("70", "70", 70)]
    [InlineData("-2", null, -2)]
    [InlineData("0", null, 0)]
    [InlineData("1 200", null, null)]
    [InlineData(null, null, null)]
    public void WrittenNumbers_ShouldRefuseGroupingAndWhatIsNotPositive(
        string? text,
        string? positive,
        int? whole)
    {
        SourceNumbers.PositiveDecimal(text).Should().Be(positive is null ? null : decimal.Parse(positive, System.Globalization.CultureInfo.InvariantCulture));
        SourceNumbers.WholeNumber(text).Should().Be(whole);
    }
}
