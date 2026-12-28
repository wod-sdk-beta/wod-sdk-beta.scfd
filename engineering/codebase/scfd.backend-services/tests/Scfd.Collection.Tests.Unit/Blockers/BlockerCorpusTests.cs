using System.Text.RegularExpressions;
using AwesomeAssertions;
using Scfd.Collection.Tests.Unit.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Collection.Testing;

namespace Scfd.Collection.Tests.Unit.Blockers;

/// <summary>Reads every sample answer of the corpus through the real fetch and checks what it stops.</summary>
public sealed partial class BlockerCorpusTests
{
    private static readonly string Corpus = Path.Combine(AppContext.BaseDirectory, "Blockers", "Corpus");
    private static readonly Uri Asked = new("https://blocked.example/item/1");
    private static readonly Uri Beside = new("https://blocked.example/item/2");

    private static readonly IReadOnlyList<string> Folders = [.. Directory.EnumerateDirectories(Corpus).Order(StringComparer.Ordinal)];

    public static TheoryData<string> Cases => [.. Folders.Select(folder => Path.GetFileName(folder))];

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Fetch_ShouldNameTheBlockerAndStopOnlyItsLevel(string name)
    {
        var expected = BlockerCase.Read(Path.Combine(Corpus, name));
        var origin = new BlockerOrigin().Page(Beside, "<html><h1>Another page</h1></html>", "text/html").Raise(Asked, expected);
        var host = new FetchTestHost { TransportFactory = origin };

        var blocked = await host.Fetcher.FetchAsync(new() { Uri = Asked });
        int sent = origin.Requests.Count;
        var beside = await host.Fetcher.FetchAsync(new() { Uri = Beside });

        (blocked.OutcomeType, blocked.ChallengeType).Should().Be((expected.OutcomeType, expected.ChallengeType));
        var pause = expected.RetryAfter ?? host.Options.RefusalBackoff;
        host.Hosts.State.PausedUntil.Should().Be(expected.IsHostPaused ? host.Clock.Now + pause : null);
        beside.OutcomeType.Should().Be(expected.IsHostPaused ? expected.OutcomeType : FetchOutcomeType.Ok, "a paused host answers as it did");
        if (!expected.IsHostPaused)
            return;

        (beside.ChallengeType, beside.RetryAfter).Should().Be((expected.ChallengeType, pause));
        origin.Requests.Should().HaveCount(sent, "a paused host is asked for nothing");
    }

    [Fact]
    public void Corpus_ShouldHoldACase_ForEachKindOfTheMap()
    {
        string map = File.ReadAllText(MapPath()).Split("## Kinds", 2)[1].Split("\n## ", 2)[0];
        var kinds = Row().Matches(map).Select(row => row.Groups[1].Value).Where(kind => kind is not ("Kind" or "---")).Distinct();

        var sampled = Folders.Select(folder => BlockerCase.Read(folder).Kind).Where(kind => kind != "None").Distinct();

        sampled.Should().BeEquivalentTo(kinds);
    }

    private static string MapPath()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            string map = Path.Combine(folder.FullName, "engineering", "architecture", "blockers", "blockers.md");
            if (File.Exists(map))
                return map;
        }

        throw new FileNotFoundException("No blockers.md above the test output.");
    }

    /// <summary>Matches a row's first cell up to its colon or parenthesis.</summary>
    [GeneratedRegex(@"^\| ([^|:(]+?)(?: \(|:| \|)", RegexOptions.Multiline)]
    private static partial Regex Row();
}
