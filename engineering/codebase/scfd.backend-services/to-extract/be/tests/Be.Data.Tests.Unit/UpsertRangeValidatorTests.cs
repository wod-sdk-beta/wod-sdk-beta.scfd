using AwesomeAssertions;
using FluentValidation;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Be.Data.Tests.Unit;

using RangeValidation = (IReadOnlyList<int> ValidIndices, IReadOnlyList<IndexedRangeWriteFailureModel> Failures);

/// <summary>Checks range validation over a sample entity with a numeric ID and a composite key.</summary>
public sealed class UpsertRangeValidatorTests
{
    private static readonly UpsertRangeOptions PerItem =
        new() { ValidationProcessingMethod = RangeProcessingMethod.PerItem };
    private static readonly FluentValidationAdapter<CrateEntity> Crates = new([new CrateValidator()]);
    private static readonly FieldError Closed = new()
    {
        Property = "Shelf", Code = "ShelfClosed", Message = "The shelf is closed.",
    };

    [Fact]
    public void Validate_ShouldKeepEveryIndex_WhenTheRangeIsValid()
    {
        var result = Validate([new(1, "north", "tea"), new(2, "north", "milk"), new(3, "south", "tea")]);

        result.ValidIndices.Should().Equal(0, 1, 2);
        result.Failures.Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldAcceptAnEmptyRange()
    {
        var result = Validate([]);

        result.ValidIndices.Should().BeEmpty();
        result.Failures.Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldRejectEveryRepeatedIdAndKey_TheFirstIncluded()
    {
        var result = Validate(
            [new(1, "north", "tea"), new(2, "south", "tea"), new(1, "north", "milk"), new(3, "north", "tea")], PerItem);

        result.ValidIndices.Should().Equal(1);
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(0, 2, 3);
        Fields(result.Failures[0]).Select(Describe).Should().Equal(
            "DuplicateId:Id:Supply each row ID once.", "DuplicateKey:Label:Supply each key once.");
        Fields(result.Failures[1]).Select(Describe).Should().Equal("DuplicateId:Id:Supply each row ID once.");
        Fields(result.Failures[2]).Select(Describe).Should().Equal("DuplicateKey:Label:Supply each key once.");
    }

    [Fact]
    public void Validate_ShouldNeverCountADefaultIdOrABlankKeyAsRepeated()
    {
        var result = Validate(
            [new(0, "north", "tea"), new(0, "north", "milk"), new(1, " ", "tea"), new(2, " ", "tea")],
            options: PerItem);

        result.ValidIndices.Should().Equal(0, 1, 2, 3);
        result.Failures.Should().BeEmpty();
    }

    [Fact]
    public void Validate_ShouldReportAMissingRowAtItsPosition()
    {
        var result = Validate([new(1, "north", "tea"), null!], PerItem);

        result.ValidIndices.Should().Equal(0);
        var failure = result.Failures.Should().ContainSingle().Which;
        failure.InputIndex.Should().Be(1);
        Fields(failure).Select(Describe).Should().Equal("MissingItem::Supply a row.");
    }

    [Fact]
    public void Validate_ShouldMergeBothRowErrorsIntoOneDiagnostic_AndStillCountTheRefusedRow()
    {
        Func<CrateEntity, FieldError?> closedWhenBlank = static row => row.Label.Length == 0 ? Closed : null;

        var result = Validate([new(1, "north", ""), new(1, "north", "tea")], PerItem, closedWhenBlank);

        result.ValidIndices.Should().BeEmpty();
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(0, 1);
        Fields(result.Failures[0]).Select(field => field.Code).Should()
            .Equal("NotEmptyValidator", "ShelfClosed", "DuplicateId");
        Fields(result.Failures[1]).Select(field => field.Code).Should().Equal("DuplicateId");
    }

    [Fact]
    public void Validate_ShouldReportTheCallersRowErrorAlone_WhenTheRowIsOtherwiseValid()
    {
        var result = Validate([new(1, "north", "tea")], PerItem, static _ => Closed);

        result.ValidIndices.Should().BeEmpty();
        Fields(result.Failures.Should().ContainSingle().Which).Should().Equal(Closed);
    }

    [Fact]
    public void Validate_ShouldLeaveNoValidIndex_WhenAnAtomicRangeHasAFailure()
    {
        var result = Validate([new(1, "north", "tea"), new(2, "north", ""), new(3, "south", "tea")]);

        result.ValidIndices.Should().BeEmpty();
        result.Failures.Select(failure => failure.InputIndex).Should().Equal(1);
    }

    [Fact]
    public void Validate_ShouldReturnReadOnlyLists()
    {
        var result = Validate([new(1, "north", "tea"), null!], PerItem);

        ((ICollection<int>)result.ValidIndices).IsReadOnly.Should().BeTrue();
        ((ICollection<IndexedRangeWriteFailureModel>)result.Failures).IsReadOnly.Should().BeTrue();
    }

    [Fact]
    public void Validate_ShouldHonorCancellation_BeforeInspectingTheInput()
    {
        var token = new CancellationToken(canceled: true);

        Assert.Throws<OperationCanceledException>(() => Validate([null!], cancellationToken: token));
    }

    [Fact]
    public void Validate_ShouldRefuseAMissingArgument()
    {
        Func<CrateEntity, int> keyOf = static row => row.Id;
        Func<CrateEntity, FieldError?> rowErrorOf = static _ => null;

        Assert.Throws<ArgumentNullException>(
            () => UpsertRangeValidator.Validate<CrateEntity, int, int>(null!, Crates, keyOf, "Id", rowErrorOf));
        Assert.Throws<ArgumentNullException>(
            () => UpsertRangeValidator.Validate<CrateEntity, int, int>([], null!, keyOf, "Id", rowErrorOf));
        Assert.Throws<ArgumentNullException>(
            () => UpsertRangeValidator.Validate<CrateEntity, int, int>([], Crates, null!, "Id", rowErrorOf));
        Assert.Throws<ArgumentNullException>(
            () => UpsertRangeValidator.Validate<CrateEntity, int, int>([], Crates, keyOf, null!, rowErrorOf));
        Assert.Throws<ArgumentNullException>(
            () => UpsertRangeValidator.Validate<CrateEntity, int, int>([], Crates, keyOf, "Id", null!));
    }

    private static RangeValidation Validate(
        IReadOnlyList<CrateEntity> rows,
        UpsertRangeOptions options = default,
        Func<CrateEntity, FieldError?>? rowErrorOf = null,
        CancellationToken cancellationToken = default) =>
        UpsertRangeValidator.Validate<CrateEntity, int, (string, string)>(
            rows, Crates, static row => (row.Shelf, row.Label), nameof(CrateEntity.Label),
            rowErrorOf ?? (static _ => null), options, cancellationToken);

    private static IReadOnlyList<FieldError> Fields(IndexedRangeWriteFailureModel failure)
    {
        failure.Type.Should().Be(RangeWriteFailureType.Validation);
        return failure.Error.Should().BeOfType<ValidationError>().Which.Failures;
    }

    private static string Describe(FieldError field) => $"{field.Code}:{field.Property}:{field.Message}";

    private sealed record CrateEntity(
        int Id,
        string Shelf,
        string Label) : IEntityWithId<int>;

    private sealed class CrateValidator : AbstractValidator<CrateEntity>
    {
        public CrateValidator()
        {
            RuleFor(row => row.Label).NotEmpty();
        }
    }
}
