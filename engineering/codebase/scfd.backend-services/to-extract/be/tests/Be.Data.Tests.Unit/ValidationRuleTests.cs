using AwesomeAssertions;
using FluentValidation;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Validation;
using WoD.Sdk.Beta.Be.Foundation.Validation.Formats;

namespace Be.Data.Tests.Unit;

/// <summary>Pins the code, the path and the operands of the generic rules.</summary>
public sealed class ValidationRuleTests
{
    private static readonly ErrorText KindRepeated = new("tea.kind_repeated", "'{Kind}' repeats.");

    private static readonly ErrorText NameLength = new("tea.name_length", "Use at most {MaxLength} characters.");

    [Theory]
    [InlineData("abc", null)]
    [InlineData("  abc  ", null)]
    [InlineData("abcd", "Name MaximumLengthValidator")]
    [InlineData(" ", "Name NotEmptyValidator")]
    [InlineData(null, "Name NotEmptyValidator")]
    [InlineData("a\0", "Name StorableTextValidator")]
    public void MustBeName_ShouldNameTheBrokenRule(string? name, string? expected)
    {
        Codes(new Order(name, [])).Should().Equal(expected is null ? [] : [expected]);
    }

    [Fact]
    public void MustBeStorableText_ShouldRefuseHalfOfASurrogatePair()
    {
        Codes(new Order("\ud800", [])).Should().Equal("Name StorableTextValidator");
        Codes(new Order("\ud83d\ude00", [])).Should().BeEmpty();
    }

    [Fact]
    public void MustHaveAtMost_ShouldPublishItsLimit_WhenTheListIsLonger()
    {
        Codes(new Order("a", ["x", "y"])).Should().BeEmpty();

        var failure = Validator.Check(new Order("a", ["x", "y", "z"]))!.Failures.Should().ContainSingle().Subject;

        (failure.Property, failure.Code, failure.Params!["MaxCount"]).Should().Be(("Kinds", "MaximumCountValidator", (object)2));
        failure.Message.Should().Be("Send 2 items or fewer.");
    }

    [Fact]
    public void AddFailure_ShouldNameTheItem_WhenARuleReadsTheWholeList()
    {
        var error = Validator.Check(new Order("a", ["x", "x"]))!;

        error.Message.Should().Be("'x' repeats.");
        error.Failures.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Property = "Kinds[1]", Code = KindRepeated.Key });
    }

    [Fact]
    public void RuleForPayload_ShouldStartThePathAtTheBody()
    {
        var command = new FluentValidationAdapter<Command>([new CommandValidator()]);

        command.Check(new Command(new Order("", ["x", "y", "z"])))!.Failures.Select(failure => failure.Property).Should().Equal("Name", "Kinds");
    }

    [Fact]
    public void WithText_ShouldGiveTheRuleItsKeyAndText_WhenTheRuleBreaks()
    {
        var failure = new FluentValidationAdapter<Tea>([new TeaValidator()]).Inspect(new Tea("green")).Should().ContainSingle().Subject;

        failure.Code.Should().Be("tea.name_length");
        failure.Message.Should().Be("Use at most 3 characters.");
        failure.Params.Should().Contain("MaxLength", 3);
    }

    [Fact]
    public void ToFieldError_ShouldCarryTheKeyTheSentenceAndTheOperands()
    {
        var error = KindRepeated.ToFieldError("Kinds[1]", ("Kind", "x"));

        (error.Type, error.Message).Should().Be((AppErrorType.Validation, "'x' repeats."));
        error.Failures.Should().ContainSingle().Which.Should()
            .BeEquivalentTo(new { Property = "Kinds[1]", Code = KindRepeated.Key, Message = "'x' repeats.", Params = new Dictionary<string, object> { ["Kind"] = "x" } });
    }

    [Theory]
    [InlineData("""{"a":["b"]}""", true)]
    [InlineData("""{"a":"\u0000"}""", false)]
    [InlineData("""{"\ud800":1}""", false)]
    [InlineData("{", false)]
    public void IsStorableJson_ShouldReadNamesAndStrings(string json, bool expected)
    {
        StorableText.IsStorableJson(json).Should().Be(expected);
    }

    private static readonly WoD.Sdk.Beta.Be.Foundation.Validation.IValidator<Order> Validator = new FluentValidationAdapter<Order>([new OrderValidator()]);

    private static IEnumerable<string> Codes(Order order)
    {
        return Validator.Check(order)?.Failures.Select(failure => $"{failure.Property} {failure.Code}") ?? [];
    }

    private sealed record Order(string? Name, IReadOnlyList<string> Kinds);

    private sealed record Command(Order Order);

    private sealed record Tea(string Name);

    private sealed class TeaValidator : AbstractValidator<Tea>
    {
        public TeaValidator()
        {
            RuleFor(tea => tea.Name).MaximumLength(3).WithText(NameLength);
        }
    }

    private sealed class OrderValidator : AbstractValidator<Order>
    {
        public OrderValidator()
        {
            RuleLevelCascadeMode = CascadeMode.Stop;
            RuleFor(order => order.Name).MustBeName(3);
            RuleFor(order => order.Kinds).MustHaveAtMost(2);
            RuleFor(order => order.Kinds).Custom((kinds, context) =>
            {
                if (kinds.Count == 2 && kinds[0] == kinds[1])
                    context.AddFailure($"{context.PropertyPath}[1]", KindRepeated, ("Kind", kinds[1]));
            });
        }
    }

    private sealed class CommandValidator : AbstractValidator<Command>
    {
        public CommandValidator()
        {
            this.RuleForPayload(command => command.Order, new OrderValidator());
        }
    }
}
