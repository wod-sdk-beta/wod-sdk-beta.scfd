using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Data.Abstractions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Validation;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>Checks retained content rows against any repository with detached reads and validated inserts.</summary>
/// <typeparam name="TRepository">The repository contract.</typeparam>
/// <typeparam name="TEntity">The row type.</typeparam>
public abstract class ContentRepositoryConformance<TRepository, TEntity>
    where TRepository : class, IReadRepository<TEntity, Guid>, ICreateRepository<TEntity>
    where TEntity : class, IEntityWithId<Guid>
{
    /// <summary>Supplies one repository scope, a valid row and a different invalid row for each check.</summary>
    /// <param name="check">The assertions to run in the scope.</param>
    /// <returns>The completion of the check.</returns>
    protected abstract Task WithRowsAsync(Func<TRepository, TEntity, TEntity, Task> check);

    [Fact]
    public Task CreateRangeAsync_ShouldRejectTheWholeBatchAndAllowRetryInTheSameScope() =>
        WithRowsAsync(async (repository, valid, invalid) =>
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
        });

    [Fact]
    public Task Reads_ShouldReturnDetachedRowsWithoutExposingDeletion() =>
        WithRowsAsync(async (repository, valid, _) =>
        {
            repository.Should().NotBeAssignableTo<IWriteRepository<TEntity, Guid>>();
            (await repository.CreateRangeAsync([valid, valid])).Should().BeOfType<Result.Failure>();
            (await repository.CreateRangeAsync([valid])).IsSuccess.Should().BeTrue();

            var read = await repository.GetByIdAsync(valid.Id);
            read.Should().NotBeNull().And.NotBeSameAs(valid);
            (await repository.GetAllAsync()).Should().ContainSingle(row => row.Id == valid.Id)
                .Which.Should().NotBeSameAs(read);
            (await repository.ExistsAsync(valid.Id)).Should().BeTrue();
        });
}
