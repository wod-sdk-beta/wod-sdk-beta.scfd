using System.Reflection;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Ranges;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Be.Data.Tests.Unit;

/// <summary>Checks how the factory assembles and rejects range results for one stored projection.</summary>
/// <typeparam name="TStored">The stored entity type or its identifier type.</typeparam>
public abstract class UpsertRangeResultFactoryTests<TStored> where TStored : notnull
{
    private static readonly UpsertRangeOptions PerItem = new()
    {
        ValidationProcessingMethod = RangeProcessingMethod.PerItem, WriteProcessingMethod = RangeProcessingMethod.PerItem,
    };

    /// <summary>Creates a stored value different from every earlier one.</summary>
    protected abstract TStored NewStored();

    // --- Complete: assembly ---

    [Fact]
    public void Complete_ShouldReturnOneSlotPerInputInOrder_WhenOutcomesAndFailuresAreMixed()
    {
        var first = Outcome(UpsertActionType.Inserted);
        var third = Outcome(UpsertActionType.Unchanged);
        var invalid = RangeWriteFailureModel.Validation(1, AppErrorFactory.Validation());
        var rejected = RangeWriteFailureModel.Write(AppErrorFactory.Conflict(), inputIndex: 3);

        var slots = Slots(UpsertRangeResultFactory.Complete<TStored>(4, [(0, first), (2, third)], [invalid, rejected], PerItem));

        slots.Select(slot => slot.IsSuccess).Should().Equal(true, false, true, false);
        OutcomeAt(slots, 0).Should().BeSameAs(first);
        FailureAt(slots, 1).Should().BeSameAs(invalid);
        OutcomeAt(slots, 2).Should().BeSameAs(third);
        FailureAt(slots, 3).Should().BeSameAs(rejected);
    }

    [Theory]
    [InlineData("OFOF")]
    [InlineData("FOFO")]
    [InlineData("OOFF")]
    [InlineData("FFOO")]
    [InlineData("OFFO")]
    [InlineData("FOOF")]
    [InlineData("OOO")]
    [InlineData("FFF")]
    [InlineData("O")]
    [InlineData("F")]
    public void Complete_ShouldKeepInputOrder_WhateverTheInterleavingOfOutcomesAndFailures(string pattern)
    {
        var outcomes = new List<(int InputIndex, UpsertOutcomeModel<TStored> Outcome)>();
        var failures = new List<IndexedRangeWriteFailureModel>();
        var expected = new object[pattern.Length];
        for (var index = 0; index < pattern.Length; index++)
        {
            if (pattern[index] == 'O')
            {
                var outcome = Outcome(UpsertActionType.Inserted);
                outcomes.Add((index, outcome));
                expected[index] = outcome;
            }
            else
            {
                var failure = RangeWriteFailureModel.Validation(index, AppErrorFactory.Validation());
                failures.Add(failure);
                expected[index] = failure;
            }
        }

        var slots = Slots(UpsertRangeResultFactory.Complete<TStored>(pattern.Length, outcomes, failures, PerItem));

        slots.Should().HaveCount(pattern.Length);
        for (var index = 0; index < pattern.Length; index++)
            slots[index].Match<object>(outcome => outcome, failure => failure).Should().BeSameAs(expected[index]);
    }

    [Theory]
    [InlineData(UpsertActionType.Inserted)]
    [InlineData(UpsertActionType.Updated)]
    [InlineData(UpsertActionType.Unchanged)]
    public void Complete_ShouldKeepEachActionAndStoredValue(UpsertActionType action)
    {
        var stored = NewStored();

        var slots = Slots(UpsertRangeResultFactory.Complete<TStored>(
            1, [(0, new UpsertOutcomeModel<TStored> { ActionType = action, StoredValue = stored })], []));

        OutcomeAt(slots, 0).ActionType.Should().Be(action);
        OutcomeAt(slots, 0).StoredValue.Should().Be(stored);
    }

    [Fact]
    public void Complete_ShouldCompleteWithAnEmptyList_WhenThereAreNoInputs()
    {
        var result = UpsertRangeResultFactory.Complete<TStored>(0, [], []);

        result.IsSuccess.Should().BeTrue();
        Slots(result).Should().BeEmpty();
    }

    [Fact]
    public void Complete_ShouldReturnOnlyFailedSlots_WhenEveryInputIsRejected()
    {
        var first = RangeWriteFailureModel.Validation(0, AppErrorFactory.Validation());
        var second = RangeWriteFailureModel.Validation(1, AppErrorFactory.Validation());

        var slots = Slots(UpsertRangeResultFactory.Complete<TStored>(2, [], [first, second], PerItem));

        slots.Select(slot => slot.IsSuccess).Should().Equal(false, false);
        FailureAt(slots, 0).Should().BeSameAs(first);
        FailureAt(slots, 1).Should().BeSameAs(second);
    }

    [Fact]
    public void Complete_ShouldNotShareTheCallersLists()
    {
        var outcomes = new List<(int InputIndex, UpsertOutcomeModel<TStored> Outcome)> { (0, Outcome(UpsertActionType.Inserted)) };
        var failures = new List<IndexedRangeWriteFailureModel> { RangeWriteFailureModel.Validation(1, AppErrorFactory.Validation()) };
        var slots = Slots(UpsertRangeResultFactory.Complete<TStored>(2, outcomes, failures, PerItem));
        var first = OutcomeAt(slots, 0);
        var second = FailureAt(slots, 1);

        outcomes.Clear();
        failures.Clear();
        outcomes.Add((1, Outcome(UpsertActionType.Updated)));

        slots.Should().HaveCount(2);
        OutcomeAt(slots, 0).Should().BeSameAs(first);
        FailureAt(slots, 1).Should().BeSameAs(second);
        ShouldBePrivateReadOnlyCopy(slots);
    }

    // --- Complete: rejections ---

    [Fact]
    public void Complete_ShouldRejectANegativeInputCount()
    {
        var call = () => UpsertRangeResultFactory.Complete<TStored>(-1, [], []);

        call.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("inputCount");
    }

    [Fact]
    public void Complete_ShouldRejectNullLists()
    {
        var withoutOutcomes = () => UpsertRangeResultFactory.Complete<TStored>(0, null!, []);
        var withoutFailures = () => UpsertRangeResultFactory.Complete<TStored>(0, [], null!);

        withoutOutcomes.Should().ThrowExactly<ArgumentNullException>().WithParameterName("outcomes");
        withoutFailures.Should().ThrowExactly<ArgumentNullException>().WithParameterName("failures");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void Complete_ShouldRejectAnOutcomeIndexOutOfBounds(int index)
    {
        var call = () => UpsertRangeResultFactory.Complete<TStored>(2, [(index, Outcome(UpsertActionType.Inserted))], []);

        call.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("outcomes");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void Complete_ShouldRejectAFailureIndexOutOfBounds(int index)
    {
        var failure = RangeWriteFailureModel.Validation(index, AppErrorFactory.Validation());
        var call = () => UpsertRangeResultFactory.Complete<TStored>(2, [], [failure]);

        call.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("failures");
    }

    [Fact]
    public void Complete_ShouldRejectANegativeFailureIndex()
    {
        var failure = IndexedFailure(-1, RangeWriteFailureType.Validation, AppErrorFactory.Validation());
        var call = () => UpsertRangeResultFactory.Complete<TStored>(2, [], [failure]);

        call.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("failures");
    }

    [Fact]
    public void Complete_ShouldRejectARepeatedOutcomeIndex()
    {
        var call = () => UpsertRangeResultFactory.Complete<TStored>(
            2, [(1, Outcome(UpsertActionType.Inserted)), (1, Outcome(UpsertActionType.Inserted))],
            [RangeWriteFailureModel.Validation(0, AppErrorFactory.Validation())]);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("outcomes");
    }

    [Fact]
    public void Complete_ShouldRejectDescendingOutcomeIndices()
    {
        var call = () => UpsertRangeResultFactory.Complete<TStored>(
            2, [(1, Outcome(UpsertActionType.Inserted)), (0, Outcome(UpsertActionType.Inserted))], []);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("outcomes");
    }

    [Fact]
    public void Complete_ShouldRejectARepeatedFailureIndex()
    {
        var call = () => UpsertRangeResultFactory.Complete<TStored>(
            2, [], [Validation(1), Validation(1)]);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("failures");
    }

    [Fact]
    public void Complete_ShouldRejectDescendingFailureIndices()
    {
        var call = () => UpsertRangeResultFactory.Complete<TStored>(2, [], [Validation(1), Validation(0)]);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("failures");
    }

    [Fact]
    public void Complete_ShouldRejectAnIndexUsedByAnOutcomeAndAFailure()
    {
        var call = () => UpsertRangeResultFactory.Complete<TStored>(
            2, [(0, Outcome(UpsertActionType.Inserted)), (1, Outcome(UpsertActionType.Inserted))], [Validation(1)]);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("failures");
    }

    [Fact]
    public void Complete_ShouldRejectAMissingSlot()
    {
        var call = () => UpsertRangeResultFactory.Complete<TStored>(
            3, [(0, Outcome(UpsertActionType.Inserted))], [Validation(2)]);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("inputCount");
    }

    [Fact]
    public void Complete_ShouldRejectAnInputCountWithoutSlots()
    {
        var call = () => UpsertRangeResultFactory.Complete<TStored>(int.MaxValue, [], []);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("inputCount");
    }

    [Fact]
    public void Complete_ShouldRejectANullOutcome()
    {
        var call = () => UpsertRangeResultFactory.Complete<TStored>(1, [(0, null!)], []);

        call.Should().ThrowExactly<ArgumentNullException>().WithParameterName("outcomes");
    }

    [Fact]
    public void Complete_ShouldRejectAnUndefinedAction()
    {
        var outcome = new UpsertOutcomeModel<TStored> { ActionType = (UpsertActionType)99, StoredValue = NewStored() };
        var call = () => UpsertRangeResultFactory.Complete<TStored>(1, [(0, outcome)], []);

        call.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("outcomes");
    }

    [Fact]
    public void Complete_ShouldRejectANullFailure()
    {
        var call = () => UpsertRangeResultFactory.Complete<TStored>(1, [], [null!]);

        call.Should().ThrowExactly<ArgumentNullException>().WithParameterName("failures");
    }

    [Fact]
    public void Complete_ShouldRejectAFailureWithoutAnError()
    {
        var failure = IndexedFailure(0, RangeWriteFailureType.Validation, null);
        var call = () => UpsertRangeResultFactory.Complete<TStored>(1, [], [failure]);

        call.Should().ThrowExactly<ArgumentNullException>().WithParameterName("failures");
    }

    [Fact]
    public void Complete_ShouldRejectAFailureOfAnUndefinedType()
    {
        var failure = IndexedFailure(0, (RangeWriteFailureType)99, AppErrorFactory.Validation());
        var call = () => UpsertRangeResultFactory.Complete<TStored>(1, [], [failure]);

        call.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("failures");
    }

    // --- Complete: what the range's policies forbid ---

    [Theory]
    [InlineData(RangeWriteFailureType.Validation, RangeProcessingMethod.Atomic, RangeProcessingMethod.PerItem)]
    [InlineData(RangeWriteFailureType.Write, RangeProcessingMethod.PerItem, RangeProcessingMethod.Atomic)]
    public void Complete_ShouldRejectAFailureOfAnAtomicStage(
        RangeWriteFailureType type,
        RangeProcessingMethod validation,
        RangeProcessingMethod write)
    {
        var failure = IndexedFailure(1, type, AppErrorFactory.Validation());
        var options = new UpsertRangeOptions { ValidationProcessingMethod = validation, WriteProcessingMethod = write };
        var call = () => UpsertRangeResultFactory.Complete<TStored>(2, [(0, Outcome(UpsertActionType.Inserted))], [failure], options);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("failures");
    }

    [Fact]
    public void Complete_ShouldRejectAnyFailure_UnderTheDefaultPolicies()
    {
        var call = () => UpsertRangeResultFactory.Complete<TStored>(1, [], [Validation(0)]);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("failures");
    }

    [Theory]
    [InlineData((RangeProcessingMethod)42, RangeProcessingMethod.Atomic)]
    [InlineData(RangeProcessingMethod.Atomic, (RangeProcessingMethod)42)]
    public void Complete_ShouldRejectAnUnknownPolicy(RangeProcessingMethod validation, RangeProcessingMethod write)
    {
        var options = new UpsertRangeOptions { ValidationProcessingMethod = validation, WriteProcessingMethod = write };
        var call = () => UpsertRangeResultFactory.Complete<TStored>(0, [], [], options);

        call.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("options");
    }

    // --- Fail: the scenarios of the input index table ---

    [Fact]
    public void Fail_ShouldKeepTheOriginalValidationErrorAtItsIndex_WhenAtomicValidationFails()
    {
        var error = ValidationError.From(
        [
            new FieldError { Property = "Key", Code = "Invalid", Message = "Invalid key." },
            new FieldError { Property = "Name", Code = "Required", Message = "Name is required." },
        ]);
        var invalid = RangeWriteFailureModel.Validation(1, error);

        var causes = Causes(UpsertRangeResultFactory.Fail<TStored>(4, [invalid]));

        causes.Should().HaveCount(1);
        causes[0].Should().BeSameAs(invalid);
        causes[0].Error.Should().BeOfType<ValidationError>().Which.Failures
            .Select(field => field.Property).Should().Equal("Key", "Name");
    }

    [Fact]
    public void Fail_ShouldReturnOneUnindexedWriteFailure_WhenAnAtomicConstraintFails()
    {
        var write = RangeWriteFailureModel.Write(AppErrorFactory.Conflict());

        var causes = Causes(UpsertRangeResultFactory.Fail<TStored>(4, [write]));

        causes.Should().HaveCount(1);
        causes[0].Should().BeSameAs(write).And.BeOfType<RangeWriteFailureModel>();
    }

    [Fact]
    public void Fail_ShouldAppendTheRangeWideFailureAfterTheValidationFailure()
    {
        var invalid = RangeWriteFailureModel.Validation(1, AppErrorFactory.Validation());
        var write = RangeWriteFailureModel.Write(AppErrorFactory.Conflict());

        var causes = Causes(UpsertRangeResultFactory.Fail<TStored>(4, [invalid, write]));

        ShouldBeSame(causes, invalid, write);
    }

    [Fact]
    public void Fail_ShouldKeepAnIdentifiedWriteConflictAfterTheValidationFailure()
    {
        var invalid = RangeWriteFailureModel.Validation(1, AppErrorFactory.Validation());
        var conflict = RangeWriteFailureModel.Write(AppErrorFactory.Conflict(), inputIndex: 3);

        var causes = Causes(UpsertRangeResultFactory.Fail<TStored>(4, [invalid, conflict]));

        ShouldBeSame(causes, invalid, conflict);
        causes[1].Should().BeOfType<IndexedRangeWriteFailureModel>().Which.InputIndex.Should().Be(3);
    }

    // --- Fail: ordering and copies ---

    [Fact]
    public void Fail_ShouldKeepIndexedFailuresInInputOrderBeforeEveryRangeWideFailure()
    {
        var first = RangeWriteFailureModel.Validation(0, AppErrorFactory.Validation());
        var third = RangeWriteFailureModel.Write(AppErrorFactory.Conflict(), inputIndex: 2);
        var firstRangeWide = RangeWriteFailureModel.Write(AppErrorFactory.Conflict());
        var secondRangeWide = RangeWriteFailureModel.Write(AppErrorFactory.Conflict());

        var causes = Causes(UpsertRangeResultFactory.Fail<TStored>(3, [first, third, firstRangeWide, secondRangeWide]));

        ShouldBeSame(causes, first, third, firstRangeWide, secondRangeWide);
    }

    [Fact]
    public void Fail_ShouldAcceptARangeWideFailure_WhenThereAreNoInputs()
    {
        var write = RangeWriteFailureModel.Write(AppErrorFactory.Conflict());

        ShouldBeSame(Causes(UpsertRangeResultFactory.Fail<TStored>(0, [write])), write);
    }

    [Fact]
    public void Fail_ShouldNotShareTheCallersList()
    {
        var invalid = RangeWriteFailureModel.Validation(0, AppErrorFactory.Validation());
        var write = RangeWriteFailureModel.Write(AppErrorFactory.Conflict());
        var failures = new List<RangeWriteFailureModel> { invalid, write };
        var causes = Causes(UpsertRangeResultFactory.Fail<TStored>(1, failures));

        failures.Clear();
        failures.Add(RangeWriteFailureModel.Write(AppErrorFactory.Conflict()));

        ShouldBeSame(causes, invalid, write);
        ShouldBePrivateReadOnlyCopy(causes);
    }

    // --- Fail: rejections ---

    [Fact]
    public void Fail_ShouldRejectANegativeInputCount()
    {
        var call = () => UpsertRangeResultFactory.Fail<TStored>(-1, [RangeWriteFailureModel.Write(AppErrorFactory.Conflict())]);

        call.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("inputCount");
    }

    [Fact]
    public void Fail_ShouldRejectANullList()
    {
        var call = () => UpsertRangeResultFactory.Fail<TStored>(1, null!);

        call.Should().ThrowExactly<ArgumentNullException>().WithParameterName("failures");
    }

    [Fact]
    public void Fail_ShouldRejectAnEmptyList()
    {
        var call = () => UpsertRangeResultFactory.Fail<TStored>(1, []);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("failures");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(int.MaxValue)]
    public void Fail_ShouldRejectAnIndexOutOfBounds(int index)
    {
        var call = () => UpsertRangeResultFactory.Fail<TStored>(2, [Validation(index)]);

        call.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("failures");
    }

    [Fact]
    public void Fail_ShouldRejectANegativeIndex()
    {
        var failure = IndexedFailure(-1, RangeWriteFailureType.Write, AppErrorFactory.Conflict());
        var call = () => UpsertRangeResultFactory.Fail<TStored>(2, [failure]);

        call.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("failures");
    }

    [Fact]
    public void Fail_ShouldRejectARepeatedIndex()
    {
        var call = () => UpsertRangeResultFactory.Fail<TStored>(
            2, [Validation(1), RangeWriteFailureModel.Write(AppErrorFactory.Conflict(), inputIndex: 1)]);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("failures");
    }

    [Fact]
    public void Fail_ShouldRejectDescendingIndices()
    {
        var call = () => UpsertRangeResultFactory.Fail<TStored>(2, [Validation(1), Validation(0)]);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("failures");
    }

    [Fact]
    public void Fail_ShouldRejectAnIndexedFailureAfterARangeWideFailure()
    {
        var call = () => UpsertRangeResultFactory.Fail<TStored>(
            2, [RangeWriteFailureModel.Write(AppErrorFactory.Conflict()), Validation(0)]);

        call.Should().ThrowExactly<ArgumentException>().WithParameterName("failures");
    }

    [Fact]
    public void Fail_ShouldRejectANullFailure()
    {
        var call = () => UpsertRangeResultFactory.Fail<TStored>(1, [Validation(0), null!]);

        call.Should().ThrowExactly<ArgumentNullException>().WithParameterName("failures");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fail_ShouldRejectAFailureWithoutAnError(bool indexed)
    {
        var failure = indexed
            ? IndexedFailure(0, RangeWriteFailureType.Write, null)
            : RangeFailure(RangeWriteFailureType.Write, null);
        var call = () => UpsertRangeResultFactory.Fail<TStored>(1, [failure]);

        call.Should().ThrowExactly<ArgumentNullException>().WithParameterName("failures");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Fail_ShouldRejectAFailureOfAnUndefinedType(bool indexed)
    {
        var failure = indexed
            ? IndexedFailure(0, (RangeWriteFailureType)99, AppErrorFactory.Conflict())
            : RangeFailure((RangeWriteFailureType)99, AppErrorFactory.Conflict());
        var call = () => UpsertRangeResultFactory.Fail<TStored>(1, [failure]);

        call.Should().ThrowExactly<ArgumentOutOfRangeException>().WithParameterName("failures");
    }

    // --- Helpers ---

    private UpsertOutcomeModel<TStored> Outcome(UpsertActionType action)
    {
        return new() { ActionType = action, StoredValue = NewStored() };
    }

    private static IndexedRangeWriteFailureModel Validation(int index)
    {
        return RangeWriteFailureModel.Validation(index, AppErrorFactory.Validation());
    }

    private static IReadOnlyList<Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>> Slots(
        Result<IReadOnlyList<Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>>,
            IReadOnlyList<RangeWriteFailureModel>> result)
    {
        return result.Match(slots => slots, _ => throw new InvalidOperationException("The range failed."));
    }

    private static IReadOnlyList<RangeWriteFailureModel> Causes(
        Result<IReadOnlyList<Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>>,
            IReadOnlyList<RangeWriteFailureModel>> result)
    {
        return result.Match(_ => throw new InvalidOperationException("The range completed."), causes => causes);
    }

    private static UpsertOutcomeModel<TStored> OutcomeAt(
        IReadOnlyList<Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>> slots,
        int index)
    {
        return slots[index].Match(
            outcome => outcome,
            _ => throw new InvalidOperationException($"Slot {index} failed."));
    }

    private static IndexedRangeWriteFailureModel FailureAt(
        IReadOnlyList<Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>> slots,
        int index)
    {
        return slots[index].Match(
            _ => throw new InvalidOperationException($"Slot {index} succeeded."),
            failure => failure);
    }

    private static void ShouldBeSame<T>(IReadOnlyList<T> actual, params T[] expected) where T : class
    {
        actual.Should().HaveCount(expected.Length);
        for (var index = 0; index < expected.Length; index++)
            actual[index].Should().BeSameAs(expected[index]);
    }

    private static void ShouldBePrivateReadOnlyCopy<T>(IReadOnlyList<T> list)
    {
        list.Should().NotBeAssignableTo<List<T>>().And.NotBeAssignableTo<T[]>();
        if (list is not IList<T> mutable)
            return;

        var before = list.ToArray();
        mutable.IsReadOnly.Should().BeTrue();
        var add = () => mutable.Add(before[0]);
        var replace = () => mutable[0] = before[^1];
        var clear = mutable.Clear;
        add.Should().Throw<NotSupportedException>();
        replace.Should().Throw<NotSupportedException>();
        clear.Should().Throw<NotSupportedException>();
        list.Should().Equal(before);
    }

    // The public factories reject a null error and an undefined type, so a broken failure is built without its constructor.
    private static RangeWriteFailureModel RangeFailure(RangeWriteFailureType type, AppError? error)
    {
        var failure = (RangeWriteFailureModel)RuntimeHelpers.GetUninitializedObject(typeof(RangeWriteFailureModel));
        SetField(failure, typeof(RangeWriteFailureModel), nameof(RangeWriteFailureModel.Type), type);
        SetField(failure, typeof(RangeWriteFailureModel), nameof(RangeWriteFailureModel.Error), error);
        return failure;
    }

    private static IndexedRangeWriteFailureModel IndexedFailure(
        int index,
        RangeWriteFailureType type,
        AppError? error)
    {
        var failure = (IndexedRangeWriteFailureModel)RuntimeHelpers.GetUninitializedObject(
            typeof(IndexedRangeWriteFailureModel));
        SetField(failure, typeof(RangeWriteFailureModel), nameof(RangeWriteFailureModel.Type), type);
        SetField(failure, typeof(RangeWriteFailureModel), nameof(RangeWriteFailureModel.Error), error);
        SetField(failure, typeof(IndexedRangeWriteFailureModel), nameof(IndexedRangeWriteFailureModel.InputIndex), index);
        return failure;
    }

    private static void SetField(
        object target,
        Type owner,
        string property,
        object? value)
    {
        owner.GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(target, value);
    }
}
