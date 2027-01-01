using System.Data;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;

namespace Scfd.Tests.Integration.Repositories;

/// <summary>Runs a range write against a rival whose transaction commits while the write waits.</summary>
internal static class UpsertRangeRival
{
    /// <summary>Starts the write behind the rival's uncommitted rows, then commits the rival.</summary>
    /// <typeparam name="T">The write's answer.</typeparam>
    /// <param name="host">The host both writers share.</param>
    /// <param name="rival">The rival's writes, inside its own transaction.</param>
    /// <param name="contender">The write that has to wait for the rival.</param>
    internal static async Task<T> RaceAsync<T>(
        RepositoryHost host,
        Func<IServiceProvider, Task> rival,
        Func<Task<T>> contender)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        await using var scope = host.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<ScfdDbContext>().Database;
        await using var transaction =
            await database.BeginTransactionAsync(IsolationLevel.ReadCommitted, deadline.Token);
        await rival(scope.ServiceProvider);

        var pending = contender();
        // A transaction keeps its first view of the sessions, so the probe runs outside the rival's.
        await using var blocked = host.Services
            .GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey)
            .CreateCommand("SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE $1 = ANY(pg_blocking_pids(pid)))");
        blocked.Parameters.Add(new() { Value = ((NpgsqlConnection)database.GetDbConnection()).ProcessID });
        while (await blocked.ExecuteScalarAsync(deadline.Token) is not true)
        {
            pending.IsCompleted.Should().BeFalse("the contender waits on the rival's row");
            await Task.Delay(10, deadline.Token);
        }

        await transaction.CommitAsync(deadline.Token);
        return await pending.WaitAsync(deadline.Token);
    }

    /// <summary>Executes SQL on the scope's connection, inside its transaction when it has one.</summary>
    /// <param name="services">The scope's services.</param>
    /// <param name="sql">The command text.</param>
    internal static Task ExecuteAsync(IServiceProvider services, string sql)
    {
        return services.GetRequiredService<ScfdDbContext>().Database.ExecuteSqlRawAsync(sql);
    }
}
