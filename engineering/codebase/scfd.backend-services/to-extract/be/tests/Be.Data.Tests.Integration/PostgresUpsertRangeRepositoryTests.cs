using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Data.Postgres.Repositories;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Identifiers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Be.Data.Tests.Integration;

using RangeResult = Result<
    IReadOnlyList<Result<UpsertOutcomeModel<Guid>, IndexedRangeWriteFailureModel>>,
    IReadOnlyList<RangeWriteFailureModel>>;

/// <summary>Checks the range upsert base over a sample table on a real server.</summary>
public sealed class PostgresUpsertRangeRepositoryTests(PostgresDatabase database)
    : IClassFixture<PostgresDatabase>, IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await using var command = database.DataSource.CreateCommand("""
            CREATE TABLE IF NOT EXISTS crates (id uuid PRIMARY KEY, key text NOT NULL, label text NOT NULL,
                CONSTRAINT ux_crates_key UNIQUE (key), CONSTRAINT ux_crates_label UNIQUE (label),
                CONSTRAINT ck_crates_label CHECK (label <> 'closed'));
            TRUNCATE crates;
            """);
        await command.ExecuteNonQueryAsync();
    }

    public Task DisposeAsync()
    {
        return Task.CompletedTask;
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldReturnTheStoredIds_WhenTheProposedOnesDiffer()
    {
        CrateEntity north = Crate("north", "tea"), south = Crate("south", "milk"), east = Crate("east", "salt");
        (await UpsertAsync(north, south)).IsSuccess.Should().BeTrue();

        var result = await UpsertAsync(Crate("south", "milk"), east, Crate("north", "coffee"));

        result.Should().BeOfType<RangeResult.Success>().Which.Value
            .Select(item => item.Match(outcome => (outcome.ActionType, outcome.StoredValue), _ => default))
            .Should().Equal(
                (UpsertActionType.Unchanged, south.Id),
                (UpsertActionType.Inserted, east.Id),
                (UpsertActionType.Updated, north.Id));
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldFailTheWholeRange_WhenTheMappingKnowsTheViolation()
    {
        var result = await UpsertAsync(Crate("north", "tea"), Crate("south", "tea"));

        result.Should().BeOfType<RangeResult.Failure>().Which.Error.Should().ContainSingle()
            .Which.Error.Message.Should().Be("The label is taken.");
        (await CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task UpsertRangeAsync_ShouldPropagateTheViolation_WhenTheMappingReturnsNull()
    {
        var upsert = () => UpsertAsync(Crate("north", "tea"), Crate("south", "closed"));

        (await upsert.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be("ck_crates_label");
        (await CountAsync()).Should().Be(0);
    }

    private static CrateEntity Crate(string key, string label)
    {
        return new() { Id = Guid.CreateVersion7(), Key = key, Label = label };
    }

    private async Task<RangeResult> UpsertAsync(params CrateEntity[] crates)
    {
        await using var context = new CrateContext(database.DataSource);

        return await new PostgresCrateRepository(context).UpsertRangeAsync(crates);
    }

    private async Task<int> CountAsync()
    {
        await using var context = new CrateContext(database.DataSource);

        return await new PostgresCrateRepository(context).CountAsync();
    }

    private sealed class PostgresCrateRepository(CrateContext context)
        : PostgresUpsertRangeRepository<CrateEntity, string>(
            context,
            new FluentValidationAdapter<CrateEntity>([]),
            static exception => exception.ConstraintName == "ux_crates_label"
                ? AppErrorFactory.Conflict("The label is taken.")
                : null,
            new UtcClock(TimeProvider.System),
            NullLogger.Instance)
    {
        protected override NpgsqlBatchCommand BuildConflictCheckCommand(IReadOnlyList<CrateEntity> rows)
        {
            return BuildCommand("SELECT 1 FROM unnest($1)", BuildColumnParameter(rows, static row => row.Key));
        }

        protected override AppError? ValidateConflict(CrateEntity row, NpgsqlDataReader reader)
        {
            return null;
        }

        protected override NpgsqlBatchCommand BuildUpsertCommand(IReadOnlyList<CrateEntity> rows, DateTimeOffset now)
        {
            return BuildCommand(
                """
                INSERT INTO crates AS stored (id, key, label)
                SELECT * FROM unnest($1, $2, $3)
                ON CONFLICT (key) DO UPDATE SET label = EXCLUDED.label WHERE stored.label <> EXCLUDED.label
                RETURNING stored.id, OLD.id IS NULL
                """,
                BuildColumnParameter(rows, static row => row.Id),
                BuildColumnParameter(rows, static row => row.Key),
                BuildColumnParameter(rows, static row => row.Label));
        }

        protected override NpgsqlBatchCommand BuildReadbackCommand(IReadOnlyList<CrateEntity> rows)
        {
            return BuildCommand(
                """
                SELECT i.position - 1, s.id, s.label = i.label
                FROM unnest($1, $2) WITH ORDINALITY AS i (key, label, position)
                LEFT JOIN crates s ON s.key = i.key
                ORDER BY i.position
                """,
                BuildColumnParameter(rows, static row => row.Key),
                BuildColumnParameter(rows, static row => row.Label));
        }
    }

    private sealed class CrateContext(NpgsqlDataSource dataSource) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder options)
        {
            options.UseNpgsql(dataSource);
        }

        protected override void OnModelCreating(ModelBuilder model)
        {
            model.Entity<CrateEntity>(crate =>
            {
                crate.ToTable("crates");
                crate.Property(row => row.Id).HasColumnName("id");
                crate.Property(row => row.Key).HasColumnName("key");
                crate.Property(row => row.Label).HasColumnName("label");
            });
        }
    }

    private sealed record CrateEntity : IEntityWithId<Guid>, IHasKey<string>
    {
        public required Guid Id { get; init; }

        public required string Key { get; init; }

        public required string Label { get; init; }
    }
}
