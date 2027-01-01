using WoD.Sdk.Beta.Be.Data.Abstractions;

namespace WoD.Sdk.Beta.Be.Data.Postgres.Repositories;

/// <summary>Represents what the database write of a range stored, or why it failed.</summary>
internal sealed record WrittenRangeModel
{
    /// <summary>Gets each stored row's outcome with its input position, in input order.</summary>
    public IReadOnlyList<(int InputIndex, UpsertOutcomeModel<Guid> Outcome)> Outcomes { get; init; } = [];

    /// <summary>Gets the failures; any one of them undoes the whole write.</summary>
    public IReadOnlyList<RangeWriteFailureModel> Failures { get; init; } = [];
}
