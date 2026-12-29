using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Time;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;

namespace Scfd.Tests.Integration.Posts;

/// <summary>A host that never migrates still keeps capture partitions ahead, by its own clock.</summary>
public sealed class CaptureScrubWorkerTests
{
    private const string LastPartition =
        "SELECT max(relid::regclass::text) FROM pg_partition_tree('scfd.captures') WHERE relid::regclass::text LIKE 'scfd.captures_y%'";

    [Fact]
    public async Task Worker_ShouldCreateTheMissingPartition_AtStartAndAgainADayLater()
    {
        await using var host = await ModuleHost.StartAsync();
        var dataSource = host.Services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
        const string last = "scfd.captures_y2031m08";
        host.Clock.SetUtcNow(new DateTimeOffset(2031, 5, 20, 9, 0, 0, TimeSpan.Zero));
        using var worker = new CaptureScrubWorker(host.Services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new ScfdEngineOptions()), host.Services.GetRequiredService<CapturePartitions>(), new UtcClock(host.Clock), host.Clock,
            NullLogger<CaptureScrubWorker>.Instance);

        await worker.StartAsync(CancellationToken.None);

        try
        {
            (await IsBackAsync(TimeSpan.FromSeconds(20))).Should().BeTrue("the first round runs at start");

            await DropAsync();
            // Each hour is one round; the chore is due again on the round a day after the first.
            var started = host.Clock.GetUtcNow();
            while (host.Clock.GetUtcNow() < started.AddHours(30) && !await IsBackAsync(TimeSpan.FromMilliseconds(200)))
                host.Clock.Advance(TimeSpan.FromHours(1));

            (await IsBackAsync(TimeSpan.Zero)).Should().BeTrue();
            (host.Clock.GetUtcNow() - started).Should().BeGreaterThanOrEqualTo(TimeSpan.FromDays(1));
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }

        async Task DropAsync()
        {
            await using var drop = dataSource.CreateCommand($"DROP TABLE {last}");
            await drop.ExecuteNonQueryAsync();
        }

        async Task<bool> IsBackAsync(TimeSpan patience)
        {
            var waited = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                if (await host.ScalarAsync<string>(LastPartition) == last)
                    return true;
                if (waited.Elapsed >= patience)
                    return false;

                await Task.Delay(50);
            }
        }
    }
}
