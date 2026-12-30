using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>Checks retained content rows against any repository with detached reads and validated range upserts.</summary>
internal static class ContentRepositoryConformance
{
    internal static async Task RejectInvalidRangeAsync<TRepository, TEntity>(
        TRepository repository,
        TEntity valid,
        TEntity invalid)
        where TRepository : class, IReadRepository<TEntity, Guid>, IUpsertRangeRepository<TEntity, Guid>
        where TEntity : class, IEntityWithId<Guid>
    {
        var before = await repository.CountAsync();
        var result = await repository.UpsertRangeAsync([valid, invalid]);

        var rejection = result.Causes().Should().ContainSingle().Which.Should().BeOfType<IndexedRangeWriteFailureModel>().Subject;
        rejection.Type.Should().Be(RangeWriteFailureType.Validation);
        rejection.InputIndex.Should().Be(1);
        rejection.Error.Should().BeOfType<ValidationError>().Which.Failures.Should().NotBeEmpty();
        (await repository.CountAsync()).Should().Be(before);
        (await repository.ExistsAsync(valid.Id)).Should().BeFalse();
        (await repository.GetByIdAsync(invalid.Id)).Should().BeNull();

        (await repository.UpsertRangeAsync([valid])).Outcomes().Should().Equal((UpsertActionType.Inserted, valid.Id));
        (await repository.CountAsync()).Should().Be(before + 1);
        (await repository.ExistsAsync(invalid.Id)).Should().BeFalse();
    }

    internal static async Task CheckDetachedReadsAsync<TRepository, TEntity>(
        TRepository repository,
        TEntity valid,
        TEntity _)
        where TRepository : class, IReadRepository<TEntity, Guid>, IUpsertRangeRepository<TEntity, Guid>
        where TEntity : class, IEntityWithId<Guid>
    {
        repository.Should().NotBeAssignableTo<IWriteRepository<TEntity, Guid>>();
        (await repository.UpsertRangeAsync([valid, valid])).Causes().Positions()
            .Should().Equal((RangeWriteFailureType.Validation, 0), (RangeWriteFailureType.Validation, 1));
        (await repository.UpsertRangeAsync([valid])).Outcomes().Should().Equal((UpsertActionType.Inserted, valid.Id));

        var read = await repository.GetByIdAsync(valid.Id);
        read.Should().NotBeNull().And.NotBeSameAs(valid);
        (await repository.GetAllAsync()).Should().ContainSingle(row => row.Id == valid.Id)
            .Which.Should().NotBeSameAs(read);
        (await repository.ExistsAsync(valid.Id)).Should().BeTrue();
    }
}
