using System.Data;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Postgres.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;

namespace Be.Data.Tests.Unit;

/// <summary>Checks how the two results of a range upsert pair with its inputs, and what the reader refuses.</summary>
public sealed class UpsertRangeResultReaderTests
{
    private static readonly Guid North = Guid.NewGuid();
    private static readonly Guid South = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();

    [Fact]
    public async Task ReadAsync_ShouldPairEachOutcomeWithItsInput_WhateverOrderTheUpsertReturns()
    {
        var east = Guid.NewGuid();

        var written = await ReadAsync(
            ["north", "south", "east"],
            [(east, false), (North, true)],
            [(0, North, true), (1, South, true), (2, east, true)]);

        written.Failures.Should().BeEmpty();
        written.Outcomes.Select(item => (item.InputIndex, item.Outcome.ActionType, item.Outcome.StoredValue))
            .Should().Equal(
                (10, UpsertActionType.Inserted, North),
                (11, UpsertActionType.Unchanged, South),
                (12, UpsertActionType.Updated, east));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadAsync_ShouldNameTheInput_WhenItsStoredRowIsMissingOrDiffers(bool isMissing)
    {
        var written = await ReadAsync(
            ["north", "south"],
            [(North, true)],
            [(0, North, true), (1, isMissing ? null : South, false)]);

        var failure = written.Failures.Should().ContainSingle()
            .Which.Should().BeOfType<IndexedRangeWriteFailureModel>().Which;
        failure.InputIndex.Should().Be(11);
        failure.Error.Type.Should().Be(AppErrorType.Conflict);
        failure.Error.Message.Should()
            .Be("The stored CrateEntity 'south' does not match the submitted row after the write.");
    }

    [Fact]
    public async Task ReadAsync_ShouldNameTheInputAndRefuseTheRange_WhenAWrittenRowIsGone()
    {
        var written = await ReadAsync(["north"], [(North, true)], [(0, null, false)]);

        written.Outcomes.Should().BeEmpty();
        written.Failures.Select(failure => (failure.Error.Type, (failure as IndexedRangeWriteFailureModel)?.InputIndex))
            .Should().Equal((AppErrorType.Conflict, 10), (AppErrorType.DataIntegrity, null));
    }

    [Fact]
    public async Task ReadAsync_ShouldRefuseTheRange_WhenTheUpsertWroteARowOfNoInput()
    {
        RefusesTheRange(await ReadAsync(["north"], [(North, true), (Stranger, true)], [(0, North, true)]));
    }

    [Fact]
    public async Task ReadAsync_ShouldRefuseTheRange_WhenTheUpsertReturnsOneRowTwice()
    {
        RefusesTheRange(await ReadAsync(["north"], [(North, true), (North, false)], [(0, North, true)]));
    }

    [Fact]
    public async Task ReadAsync_ShouldRefuseTheRange_WhenTheReadbackLeavesOutAnInput()
    {
        RefusesTheRange(await ReadAsync(["north", "south"], [], [(0, North, true)]));
    }

    [Fact]
    public async Task ReadAsync_ShouldRefuseTheRange_WhenTheReadbackHasARowPastTheInputs()
    {
        RefusesTheRange(await ReadAsync(["north"], [], [(0, North, true), (1, South, true)]));
    }

    [Fact]
    public async Task ReadAsync_ShouldRefuseTheRange_WhenTheReadbackIsOutOfOrder()
    {
        RefusesTheRange(await ReadAsync(["north", "south"], [], [(1, South, true), (0, North, true)]));
    }

    private static void RefusesTheRange(WrittenRangeModel written)
    {
        var failure = written.Failures.Should().ContainSingle().Which;

        failure.Should().NotBeOfType<IndexedRangeWriteFailureModel>();
        failure.Error.Type.Should().Be(AppErrorType.DataIntegrity);
    }

    /// <summary>Reads two results as the server returns them; the inputs stand at positions 10, 11 and so on.</summary>
    private static async Task<WrittenRangeModel> ReadAsync(
        string[] keys,
        (Guid Id, bool IsInserted)[] upsert,
        (long Position, Guid? Id, bool IsCurrent)[] readback)
    {
        using var results = new DataSet();
        var writes = results.Tables.Add();
        writes.Columns.Add("id", typeof(Guid));
        writes.Columns.Add("is_inserted", typeof(bool));
        foreach (var (id, isInserted) in upsert)
            writes.Rows.Add(id, isInserted);

        var reads = results.Tables.Add();
        reads.Columns.Add("sent_index", typeof(long));
        reads.Columns.Add("id", typeof(Guid));
        reads.Columns.Add("is_current", typeof(bool));
        foreach (var (position, id, isCurrent) in readback)
            reads.Rows.Add(position, (object?)id ?? DBNull.Value, isCurrent);

        CrateEntity[] rows = [.. keys.Select(key => new CrateEntity(key))];
        int[] inputIndices = [.. Enumerable.Range(10, rows.Length)];
        await using var reader = results.CreateDataReader();

        return await new UpsertRangeResultReader<CrateEntity, string>(rows, inputIndices)
            .ReadAsync(reader, CancellationToken.None);
    }

    private sealed record CrateEntity(string Key) : IHasKey<string>;
}
