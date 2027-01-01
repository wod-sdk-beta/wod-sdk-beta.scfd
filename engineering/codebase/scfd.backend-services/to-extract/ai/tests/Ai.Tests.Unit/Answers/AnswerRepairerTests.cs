using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Ai.Answers;

namespace Ai.Tests.Unit.Answers;

/// <summary>The repair of an answer's values outside their list, over a small paint order.</summary>
public sealed class AnswerRepairerTests
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private static readonly AnswerRepairOptions Drop = new() { UnplacedMethod = UnplacedValueMethod.Drop, FallbackNames = ["Unsure"] };

    [Fact]
    public void Repair_ShouldAcceptAnAnswerWhoseValuesAreAllChoices()
    {
        var answer = Order();

        var result = Repair(answer, Drop);

        result.Status.Should().Be(AnswerRepairStatus.Accepted);
        result.Repairs.Should().BeEmpty();
        answer.ToJsonString().Should().Be(Order().ToJsonString());
    }

    [Theory]
    [InlineData("Dark Blue")]
    [InlineData("DARK_BLUE")]
    [InlineData("dark-blue")]
    [InlineData(" darkblue ")]
    public void Repair_ShouldWriteAnotherSpellingAsItsValue_WithNoEntry(string spelled)
    {
        var answer = Order(order => order["color"] = spelled);

        var result = Repair(answer, Drop);

        result.Status.Should().Be(AnswerRepairStatus.Repaired);
        result.Repairs.Should().BeEmpty("nothing was lost");
        answer["color"]!.GetValue<string>().Should().Be("darkBlue");
    }

    [Fact]
    public void Repair_ShouldTakeAnAliasForItsValue()
    {
        var options = Drop with
        {
            Aliases = new Dictionary<Type, IReadOnlyDictionary<string, string>>
            {
                [typeof(Color)] = new Dictionary<string, string> { ["Navy"] = "darkBlue" },
            },
        };
        var answer = Order(order => (order["color"], order["extras"]) = ("navy", new JsonArray("NAVY", "red", "dark blue")));

        var result = Repair(answer, options);

        result.Repairs.Should().BeEmpty();
        answer.Deserialize<PaintOrder>(Wire).Should().BeEquivalentTo(new { Color = Color.DarkBlue, Extras = new[] { Color.DarkBlue, Color.Red } });
    }

    [Fact]
    public void Repair_ShouldDropWhatItCannotPlace_AndNameEachPlace()
    {
        var answer = Order(order =>
        {
            order["color"] = "plaid";
            order["finish"] = "wet";
            order["extras"] = new JsonArray("red", "striped", "RED", "dark-blue");
            order["rooms"]![0]!["color"] = " Beige ";
            order["note"] = "call me";
        });

        var result = Repair(answer, Drop);

        result.Status.Should().Be(AnswerRepairStatus.Repaired);
        result.Repairs.Should().Equal(
            new AnswerRepairModel("color", AnswerRepairType.OutsideChoices, "plaid"),
            new AnswerRepairModel("finish", AnswerRepairType.OutsideChoices, "wet"),
            new AnswerRepairModel("extras[1]", AnswerRepairType.OutsideChoices, "striped"),
            new AnswerRepairModel("rooms[0].color", AnswerRepairType.OutsideChoices, " Beige "),
            new AnswerRepairModel("note", AnswerRepairType.UnknownProperty, null));
        var read = answer.Deserialize<PaintOrder>(Wire)!;
        (read.Color, read.Finish).Should().Be((Color.Unsure, (Finish?)null), "the fallback stands in, or null where the field takes it");
        read.Extras.Should().Equal(Color.Red, Color.DarkBlue);
        read.Rooms.Single().Color.Should().Be(Color.Unsure);
    }

    [Fact]
    public void Repair_ShouldRejectAnAnswer_WhenARequiredFieldHasNoFallback()
    {
        var answer = Order(order => order["size"] = "huge");

        var result = Repair(answer, Drop);

        result.Status.Should().Be(AnswerRepairStatus.Rejected);
        result.Repairs.Should().Equal(new AnswerRepairModel("size", AnswerRepairType.OutsideChoices, "huge"));
        answer["size"]!.GetValue<string>().Should().Be("huge");
    }

    [Theory]
    [InlineData("""{"color":"plaid"}""")]
    [InlineData("""{"extras":["plaid"]}""")]
    public void Repair_ShouldRejectAnyUnplacedValue_WhenAsked(string change)
    {
        var answer = Order(order => Merge(order, change));

        var result = Repair(answer, Drop with { UnplacedMethod = UnplacedValueMethod.Reject });

        result.Status.Should().Be(AnswerRepairStatus.Rejected);
        result.Repairs.Should().ContainSingle().Which.Value.Should().Be("plaid");
    }

    [Fact]
    public void Repair_ShouldKeepAnUnplacedValueWithItsEntry_WhenAsked()
    {
        var answer = Order(order => (order["color"], order["extras"]) = ("plaid", new JsonArray("Red", "striped")));

        var result = Repair(answer, Drop with { UnplacedMethod = UnplacedValueMethod.Keep });

        result.Status.Should().Be(AnswerRepairStatus.Repaired);
        result.Repairs.Select(repair => repair.Field).Should().Equal("color", "extras[1]");
        answer["color"]!.GetValue<string>().Should().Be("plaid");
        answer["extras"]!.AsArray().Select(value => value!.GetValue<string>()).Should().Equal("red", "striped");
    }

    [Fact]
    public void Repair_ShouldAddAnOptionalMemberTheModelLeftOut_AsNullWithNoEntry()
    {
        var answer = Order(order => order.Remove("finish"));

        var result = Repair(answer, Drop with { OptionalMembers = new Dictionary<Type, string[]> { [typeof(PaintOrder)] = ["finish"] } });

        result.Status.Should().Be(AnswerRepairStatus.Repaired);
        result.Repairs.Should().BeEmpty();
        answer.ContainsKey("finish").Should().BeTrue();
        answer["finish"].Should().BeNull();
    }

    [Theory]
    [InlineData("""{"color":5}""")]
    [InlineData("""{"extras":["red",3]}""")]
    [InlineData("""{"rooms":"hall"}""")]
    public void Repair_ShouldLeaveAWrongJsonTypeToTheRead(string change)
    {
        var answer = Order(order => Merge(order, change));

        Repair(answer, Drop).Status.Should().Be(AnswerRepairStatus.Accepted);

        FluentActions.Invoking(() => answer.Deserialize<PaintOrder>(Wire)).Should().Throw<JsonException>();
    }

    [Theory]
    [InlineData("""{"color":"red","color":"red"}""")]
    [InlineData("""{"color":"red","rooms":[{"name":"a","name":"b"}]}""")]
    public void Repair_ShouldRejectAPropertyNamedTwice(string json)
    {
        Repair(JsonNode.Parse(json)!.AsObject(), Drop).Status.Should().Be(AnswerRepairStatus.Rejected);
    }

    [Fact]
    public void Repair_ShouldKnowAPropertyInAnotherCase_WhenTheReadDoes()
    {
        var answer = JsonNode.Parse("""{"Color":"dark blue","size":"large","extras":[],"rooms":[]}""")!.AsObject();

        var result = Repair(answer, Drop with { OptionalMembers = new Dictionary<Type, string[]> { [typeof(PaintOrder)] = ["color", "finish"] } });

        result.Repairs.Should().BeEmpty();
        answer.Deserialize<PaintOrder>(Wire)!.Color.Should().Be(Color.DarkBlue);
    }

    [Fact]
    public void Repair_ShouldTakeAPropertyInAnotherCaseOut_WhenTheReadRefusesIt()
    {
        var answer = JsonNode.Parse("""{"Color":"red"}""")!.AsObject();

        var result = new AnswerRepairer(new JsonSerializerOptions(Wire) { PropertyNameCaseInsensitive = false }, Drop).Repair(answer, typeof(PaintOrder));

        result.Repairs.Should().Equal(new AnswerRepairModel("Color", AnswerRepairType.UnknownProperty, null));
    }

    [Theory]
    [InlineData("Dark-Blue", "DarkBlue")]
    [InlineData("DarkBlue", "DarkBlue")]
    public void Repair_ShouldWriteTheNamesOfThePropertysOwnConverter(string given, string written)
    {
        var answer = new JsonObject { ["shade"] = given };

        foreach (var wire in new[] { Wire, new JsonSerializerOptions(JsonSerializerDefaults.Web) })
            new AnswerRepairer(wire, Drop).Repair(answer, typeof(Swatch)).Status.Should().NotBe(AnswerRepairStatus.Rejected);

        answer["shade"]!.GetValue<string>().Should().Be(written);
    }

    [Theory]
    [InlineData("""{"sides":"left, right"}""")]
    [InlineData("""{"sides":"left","size":3}""")]
    [InlineData("""{"pet":{"$type":"dog","name":"a","coat":"red"}}""")]
    public void Repair_ShouldLeaveWhatTheTypeCannotJudge(string json)
    {
        var answer = JsonNode.Parse(json)!.AsObject();

        Repair(answer, Drop, typeof(Shelf)).Status.Should().Be(AnswerRepairStatus.Accepted);

        answer.ToJsonString().Should().Be(JsonNode.Parse(json)!.ToJsonString());
    }

    [Fact]
    public void Repair_ShouldLeaveATextToTheRead_WhenTheEnumIsReadAsANumber()
    {
        new AnswerRepairer(new JsonSerializerOptions(JsonSerializerDefaults.Web), Drop).Repair(new JsonObject { ["color"] = "red" }, typeof(PaintOrder))
            .Status.Should().Be(AnswerRepairStatus.Accepted);
    }

    [Fact]
    public void Constructor_ShouldRefuseAnAliasForAValueTheEnumLacks()
    {
        var options = Drop with
        {
            Aliases = new Dictionary<Type, IReadOnlyDictionary<string, string>>
            {
                [typeof(Color)] = new Dictionary<string, string> { ["navy"] = "midnight" },
            },
        };

        FluentActions.Invoking(() => new AnswerRepairer(Wire, options)).Should().Throw<ArgumentException>().WithMessage("*midnight*");
    }

    [Fact]
    public void Choices_ShouldPlaceAListKnownOnlyAtRunTime()
    {
        var choices = new AnswerChoices(["wall-paint", "varnish", "other"], new Dictionary<string, string> { ["lacquer"] = "varnish", ["varnish"] = "other" },
            fallback: "other");

        choices.Match("Wall Paint").Should().Be("wall-paint");
        choices.Match("LACQUER").Should().Be("varnish");
        choices.Match("varnish").Should().Be("varnish", "a value's own spelling wins over an alias");
        choices.Match("tiles").Should().BeNull();
        choices.Fallback.Should().Be("other");
        FluentActions.Invoking(() => new AnswerChoices(["a"], new Dictionary<string, string>(), fallback: "b")).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Choices_ShouldKeepAValueSpelledExactly_WhenAnotherDiffersInADashOnly()
    {
        var choices = new AnswerChoices(["1-1", "11", "a_b", "ab"], new Dictionary<string, string> { ["a b"] = "a_b" }, fallback: null);

        choices.Match("1-1").Should().Be("1-1");
        choices.Match("11").Should().Be("11");
        choices.Match("1 1").Should().BeNull("it could mean either");
        choices.Match("A-B").Should().Be("a_b", "the alias settles it");
    }

    private static AnswerRepairResult Repair(
        JsonObject answer,
        AnswerRepairOptions options,
        Type? type = null)
    {
        return new AnswerRepairer(Wire, options).Repair(answer, type ?? typeof(PaintOrder));
    }

    private static JsonObject Order(Action<JsonObject>? change = null)
    {
        var order = JsonNode.Parse("""
            {"color":"red","size":"large","finish":"matte","extras":["darkBlue"],"rooms":[{"name":"hall","color":"red"}]}
            """)!.AsObject();
        change?.Invoke(order);
        return order;
    }

    private static void Merge(JsonObject order, string change)
    {
        foreach (var (name, value) in JsonNode.Parse(change)!.AsObject())
            order[name] = value?.DeepClone();
    }

    private enum Color
    {
        Red,
        DarkBlue,
        Unsure,
    }

    private enum Size
    {
        Small,
        Large,
    }

    private enum Finish
    {
        Matte,
        Gloss,
    }

    [Flags]
    private enum Sides
    {
        None = 0,
        Left = 1,
        Right = 2,
    }

    private sealed record Room(string Name, Color Color);

    private sealed record Swatch([property: JsonConverter(typeof(JsonStringEnumConverter<Color>))] Color? Shade);

    [JsonDerivedType(typeof(Dog), "dog")]
    private abstract record Pet(string Name);

    private sealed record Dog(string Name, Color Coat) : Pet(Name);

    private sealed class Shelf
    {
        public Sides Sides { get; init; }

        public Pet? Pet { get; init; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement>? More { get; init; }
    }

    private sealed record PaintOrder(
        Color Color,
        Size Size,
        Finish? Finish,
        IReadOnlyList<Color> Extras,
        IReadOnlyList<Room> Rooms);
}
