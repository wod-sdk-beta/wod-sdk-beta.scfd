using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Results;

namespace Scfd.Tests.Integration.Repositories;

using ItemResult = Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>;
using RangeResult = Result<
    IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
    IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>Reads range upsert results for assertions.</summary>
internal static class UpsertRangeResultExtensions
{
    /// <summary>Returns the item results of a completed range.</summary>
    internal static IReadOnlyList<ItemResult> Items(this RangeResult result)
    {
        return result.Should().BeOfType<RangeResult.Success>().Which.Value;
    }

    /// <summary>Returns the causes of a failed range.</summary>
    internal static IReadOnlyList<RangeWriteFailureModel> Causes(this RangeResult result)
    {
        return result.Should().BeOfType<RangeResult.Failure>().Which.Error;
    }

    /// <summary>Returns the action and stored id of every item of a range without rejections.</summary>
    internal static (UpsertActionType Action, Guid StoredId)[] Outcomes(this RangeResult result)
    {
        return [.. result.Items().Select(item => item.Should().BeOfType<ItemResult.Success>().Which.Value)
            .Select(outcome => (outcome.ActionType, outcome.StoredValue))];
    }

    /// <summary>Returns the kind and input position of every cause; a range-wide cause has no position.</summary>
    internal static (RangeWriteFailureType Type, int? InputIndex)[] Positions(
        this IEnumerable<RangeWriteFailureModel> failures)
    {
        return [.. failures.Select(failure => (failure.Type, (failure as IndexedRangeWriteFailureModel)?.InputIndex))];
    }
}
