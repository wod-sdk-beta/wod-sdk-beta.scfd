using AwesomeAssertions;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Module;

namespace Scfd.Tests.Integration.Store;

public sealed class ScfdTestDatabaseTests
{
    [Fact]
    public async Task CreateMigrated_ShouldIsolateWrites_WhenFixturesStartTogether()
    {
        var databases = await Task.WhenAll(
            ScfdTestDatabase.CreateMigratedAsync("parallel"),
            ScfdTestDatabase.CreateMigratedAsync("parallel"));
        await using var firstDatabase = databases[0];
        await using var secondDatabase = databases[1];
        await using var first = await ModuleHost.CreateAsync(firstDatabase);
        await using var second = await ModuleHost.CreateAsync(secondDatabase);

        (await first.Services.MigrateScfdOnStartupAsync()).Should().BeEmpty();
        (await second.Services.MigrateScfdOnStartupAsync()).Should().BeEmpty();
        (await first.ScalarAsync<int>("""
            CREATE TABLE public.isolation_probe(id int);
            INSERT INTO public.isolation_probe VALUES (1) RETURNING id
            """)).Should().Be(1);

        const string probe = "SELECT to_regclass('public.isolation_probe') IS NULL";
        (await first.ScalarAsync<bool>(probe)).Should().BeFalse();
        (await second.ScalarAsync<bool>(probe)).Should().BeTrue();

        await using var later = await ModuleHost.StartAsync();
        (await later.ScalarAsync<bool>(probe)).Should().BeTrue();
    }
}
