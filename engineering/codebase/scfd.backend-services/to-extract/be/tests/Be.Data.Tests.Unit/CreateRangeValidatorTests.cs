using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Be.Data.Tests.Unit;

/// <summary>Checks what a range create refuses before it writes, over a sample entity.</summary>
public sealed class CreateRangeValidatorTests
{
    private static readonly SampleEntity Tea = new(new Guid("0b1f0f6e-1111-4111-8111-000000000001"));
    private static readonly SampleEntity Milk = new(new Guid("0b1f0f6e-1111-4111-8111-000000000002"));
    private static readonly ValidationError Closed = ValidationError.From(
    [
        new FieldError { Property = "Shelf", Code = "ShelfClosed", Message = "The shelf is closed." },
    ]);

    [Fact]
    public void Validate_ShouldAcceptAnEmptyRange()
    {
        Validate([]).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldAcceptARange_WhenEveryRowIsThereAndEveryIdIsItsOwn()
    {
        Validate([Tea, Milk]).Should().BeNull();
    }

    [Fact]
    public void Validate_ShouldRefuseAMissingRow()
    {
        Describe(Validate([Tea, null!])).Should().Be("MissingItem::Supply a row.");
    }

    [Fact]
    public void Validate_ShouldRefuseARepeatedId()
    {
        Describe(Validate([Tea, Milk, new(Tea.Id)])).Should().Be("DuplicateId:Id:Supply each row ID once.");
    }

    [Fact]
    public void Validate_ShouldCountADefaultIdAsRepeated()
    {
        Describe(Validate([new(Guid.Empty), new(Guid.Empty)])).Should().Be("DuplicateId:Id:Supply each row ID once.");
    }

    [Fact]
    public void Validate_ShouldReturnTheCallersRowError()
    {
        Validate([Tea, Milk], static row => row == Milk ? Closed : null).Should().BeSameAs(Closed);
    }

    [Fact]
    public void Validate_ShouldReportTheFirstRefusedRowInInputOrder()
    {
        Validate([Tea, Milk, new(Milk.Id)], static row => row == Tea ? Closed : null).Should().BeSameAs(Closed);
        Describe(Validate([null!, Tea], static _ => Closed)).Should().Be("MissingItem::Supply a row.");
    }

    [Fact]
    public void Validate_ShouldNeverAskTheCallerAboutAMissingOrARepeatedRow()
    {
        List<SampleEntity> asked = [];

        Validate([Tea, new(Tea.Id)], Ask);
        Validate([null!], Ask);

        asked.Should().BeEmpty();

        ValidationError? Ask(SampleEntity row)
        {
            asked.Add(row);
            return null;
        }
    }

    [Fact]
    public void Validate_ShouldRefuseAMissingArgument()
    {
        Assert.Throws<ArgumentNullException>(
            () => CreateRangeValidator.Validate<SampleEntity, Guid>(null!, static _ => null));
        Assert.Throws<ArgumentNullException>(
            () => CreateRangeValidator.Validate<SampleEntity, Guid>([], null!));
    }

    private static ValidationError? Validate(
        IReadOnlyList<SampleEntity> rows,
        Func<SampleEntity, ValidationError?>? rowErrorOf = null)
    {
        return CreateRangeValidator.Validate<SampleEntity, Guid>(rows, rowErrorOf ?? (static _ => null));
    }

    private static string Describe(ValidationError? error)
    {
        var field = Assert.Single(Assert.IsType<ValidationError>(error).Failures);
        return $"{field.Code}:{field.Property}:{field.Message}";
    }
}
