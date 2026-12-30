using System.Collections.Concurrent;
using System.Globalization;
using AwesomeAssertions;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Runs random writes of several hosts and checks what the engine promises about its rows after them.</summary>
/// <remarks><c>SCFD_RANDOM_ENGINE=8</c> plays eight times as many seeds, each eight times as long.</remarks>
public sealed class RandomWriteEngineTests
{
    private static readonly int Scale = int.Parse(Environment.GetEnvironmentVariable("SCFD_RANDOM_ENGINE") ?? "1", CultureInfo.InvariantCulture);

    /// <summary>Holds what the seeds of writes made one by one must reach, so a play that does nothing never passes.</summary>
    private static readonly string[] Reached =
        ["a finished capture", "a finished check", "a finished post_preview_capture", "a finished post_follow_up_capture", "a paused lane", "a claim that lost its lease"];

    [Fact]
    public async Task Writes_ShouldKeepEveryRule_AfterEachOfThem()
    {
        var reached = await PlayAsync(firstSeed: 1, seeds: 4, steps: 200, world => world.WriteAloneAsync());

        reached.Should().Contain([.. Reached, "a late result"]);
    }

    [Fact]
    public async Task Writes_ShouldKeepEveryRule_WhenSeveralHostsWriteAtOnce()
    {
        var reached = await PlayAsync(firstSeed: 1001, seeds: 4, steps: 20, world => world.WriteTogetherAsync());

        // Which write of a round comes first is left to chance, and with it all but the most common of what a play reaches.
        reached.Should().Contain("a finished capture");
    }

    /// <summary>Plays each seed in a world of its own, up to four at once; returns what all of them reached.</summary>
    private static async Task<IReadOnlyCollection<string>> PlayAsync(
        int firstSeed,
        int seeds,
        int steps,
        Func<EngineWorld, Task<IReadOnlyList<string>>> writeAsync)
    {
        var broken = new ConcurrentBag<string>();
        var reached = new ConcurrentBag<string>();
        await Parallel.ForEachAsync(Enumerable.Range(firstSeed, seeds * Scale), new ParallelOptions { MaxDegreeOfParallelism = 4 }, async (seed, _) =>
        {
            await using var world = await EngineWorld.StartAsync(seed);
            for (int step = 1; step <= steps * Scale; step++)
                if (await writeAsync(world) is { Count: > 0 } lines)
                {
                    broken.Add($"seed {seed}, step {step} broke:\n    {string.Join("\n    ", lines)}\n  its last writes:\n    {world.LastWrites}");
                    break;
                }
            foreach (string what in await world.ReachedAsync())
                reached.Add(what);
        });

        string.Join("\n", broken).Should().BeEmpty("every rule holds");

        return [.. reached.Distinct()];
    }
}
