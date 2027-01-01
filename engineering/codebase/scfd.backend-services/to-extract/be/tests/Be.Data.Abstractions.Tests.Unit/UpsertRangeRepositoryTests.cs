using System.Linq.Expressions;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Be.Data.Abstractions.Tests.Unit;

/// <summary>Checks the two range projections from a caller's assembly without a database provider.</summary>
public sealed class UpsertRangeRepositoryTests
{
    private sealed record SampleEntity(Guid Id) : IEntityWithId<Guid>;

    [Fact]
    public void Projections_ShouldAcceptTheSameInputsAndReturnTheDeclaredStoredType()
    {
        CheckSignature<SampleEntity>(repository =>
            repository.UpsertRangeAsync(Array.Empty<SampleEntity>(), default, default));
        CheckSignature<Guid>(repository =>
            repository.UpsertRangeAsync(Array.Empty<SampleEntity>(), default, default));
    }

    private static void CheckSignature<TStored>(
        Expression<Func<IUpsertRangeRepository<SampleEntity, TStored>,
            Task<Result<IReadOnlyList<Result<UpsertOutcomeModel<TStored>, IndexedRangeWriteFailureModel>>,
                IReadOnlyList<RangeWriteFailureModel>>>>> call) where TStored : notnull
    {
        var method = ((MethodCallExpression)call.Body).Method;
        var parameters = method.GetParameters();

        typeof(IUpsertRangeRepository<SampleEntity, TStored>).GetMethods().Should().Equal(method);
        parameters.Select(parameter => parameter.ParameterType).Should().Equal(
            typeof(IReadOnlyList<SampleEntity>), typeof(UpsertRangeOptions), typeof(CancellationToken));
        parameters.Select(parameter => parameter.IsOptional).Should().Equal(false, true, true);
    }

    [Theory]
    [InlineData(UpsertActionType.Updated)]
    [InlineData(UpsertActionType.Unchanged)]
    public void Completion_ShouldKeepStoredValuesAndIndexedFailuresInOrder_ForBothProjections(UpsertActionType action)
    {
        var first = new SampleEntity(Guid.NewGuid());
        var third = new SampleEntity(Guid.NewGuid());

        CheckCompletion(first, third, action);
        CheckCompletion(first.Id, third.Id, action);
    }

    private static void CheckCompletion<TValue>(
        TValue first,
        TValue third,
        UpsertActionType action)
        where TValue : notnull
    {
        var invalid = RangeWriteFailureModel.Validation(1, InvalidFields());
        var rejected = RangeWriteFailureModel.Write(DuplicateName(), inputIndex: 3);
        var result = Result<IReadOnlyList<Result<UpsertOutcomeModel<TValue>, IndexedRangeWriteFailureModel>>,
            IReadOnlyList<RangeWriteFailureModel>>.Ok(
            [
                Result<UpsertOutcomeModel<TValue>, IndexedRangeWriteFailureModel>.Ok(
                    new() { ActionType = UpsertActionType.Inserted, StoredValue = first }),
                Result<UpsertOutcomeModel<TValue>, IndexedRangeWriteFailureModel>.Fail(invalid),
                Result<UpsertOutcomeModel<TValue>, IndexedRangeWriteFailureModel>.Ok(
                    new() { ActionType = action, StoredValue = third }),
                Result<UpsertOutcomeModel<TValue>, IndexedRangeWriteFailureModel>.Fail(rejected),
            ]);

        var items = result.Match(values => values, _ => throw new InvalidOperationException());

        items.Select(item => item.Match<UpsertActionType?>(value => value.ActionType, _ => null))
            .Should().Equal(UpsertActionType.Inserted, null, action, null);
        items.Select(item => item.Match<int?>(_ => null, error => error.InputIndex))
            .Should().Equal(null, 1, null, 3);
        items.OfType<Result<UpsertOutcomeModel<TValue>, IndexedRangeWriteFailureModel>.Success>()
            .Select(item => item.Value.StoredValue).Should().Equal(first, third);
    }

    [Fact]
    public void AtomicFailure_ShouldKeepAllRejectedFieldsAlongsideAnUnattributedWriteFailure()
    {
        var invalid = InvalidFields();
        var duplicate = DuplicateName();
        var result = Result<IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
            IReadOnlyList<RangeWriteFailureModel>>.Fail(
            [
                RangeWriteFailureModel.Validation(1, invalid),
                RangeWriteFailureModel.Write(duplicate),
            ]);

        var failures = result.Match(_ => throw new InvalidOperationException(), errors => errors);

        failures.Select(failure => failure.Type).Should().Equal(
            RangeWriteFailureType.Validation, RangeWriteFailureType.Write);
        failures[0].Should().BeOfType<IndexedRangeWriteFailureModel>().Which.InputIndex.Should().Be(1);
        failures[0].Error.Should().BeSameAs(invalid);
        failures[0].Error.Should().BeOfType<ValidationError>().Which.Failures
            .Select(field => field.Property).Should().Equal("Key", "Name");
        failures[1].Should().BeOfType<RangeWriteFailureModel>();
        failures[1].Error.Should().BeSameAs(duplicate);
    }

    private static ValidationError InvalidFields()
    {
        return ValidationError.From(
        [
            new FieldError { Property = "Key", Code = "Invalid", Message = "Invalid key." },
            new FieldError { Property = "Name", Code = "Required", Message = "Name is required." },
        ]);
    }

    private static ValidationError DuplicateName()
    {
        return ValidationError.From(
            [new FieldError { Property = "Name", Code = "Duplicate", Message = "In use." }]);
    }
}
