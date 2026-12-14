using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>Checks retained content rows against any repository with detached reads and validated inserts.</summary>
internal static class ContentRepositoryConformance
{
    internal static async Task RejectInvalidRangeAsync<TRepository, TEntity>(
        TRepository repository, TEntity valid, TEntity invalid)
        where TRepository : class, IReadRepository<TEntity, Guid>, ICreateRepository<TEntity>
        where TEntity : class, IEntityWithId<Guid>
    {
        var before = await repository.CountAsync();
        var result = await repository.CreateRangeAsync([valid, invalid]);

        var error = result.Should().BeOfType<Result.Failure>().Which.Error.Should().BeOfType<ValidationError>().Which;
        error.Failures.Should().Contain(failure => failure.Property.StartsWith("[1].", StringComparison.Ordinal));
        (await repository.CountAsync()).Should().Be(before);
        (await repository.ExistsAsync(valid.Id)).Should().BeFalse();
        (await repository.GetByIdAsync(invalid.Id)).Should().BeNull();

        (await repository.CreateAsync(valid)).IsSuccess.Should().BeTrue();
        (await repository.CountAsync()).Should().Be(before + 1);
        (await repository.ExistsAsync(invalid.Id)).Should().BeFalse();
    }

    internal static async Task CheckDetachedReadsAsync<TRepository, TEntity>(
        TRepository repository, TEntity valid, TEntity _)
        where TRepository : class, IReadRepository<TEntity, Guid>, ICreateRepository<TEntity>
        where TEntity : class, IEntityWithId<Guid>
    {
        repository.Should().NotBeAssignableTo<IWriteRepository<TEntity, Guid>>();
        (await repository.CreateRangeAsync([valid, valid])).Should().BeOfType<Result.Failure>();
        (await repository.CreateRangeAsync([valid])).IsSuccess.Should().BeTrue();

        var read = await repository.GetByIdAsync(valid.Id);
        read.Should().NotBeNull().And.NotBeSameAs(valid);
        (await repository.GetAllAsync()).Should().ContainSingle(row => row.Id == valid.Id)
            .Which.Should().NotBeSameAs(read);
        (await repository.ExistsAsync(valid.Id)).Should().BeTrue();
    }
}
