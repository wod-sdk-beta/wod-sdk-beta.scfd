using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.ScfdAdapters.Instagram;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Ocharo;

namespace ScfdAdapters.Tests.Unit;

/// <summary>A site's rule reaches the engine from the source's own package, through what a host composes.</summary>
public sealed class SourceRulesCompositionTests
{
    [Theory]
    [InlineData("craftfair", """{"applicationDeadline":"2026-10-26","applicationStatusRaw":"Applications are closed"}""", CallStatus.Closed)]
    [InlineData("uzexpocentre", """{"applicationDeadline":"2026-10-26"}""", CallStatus.Unknown)]
    [InlineData("afisha", """{"applicationDeadlineEvidence":{"date":"2026-10-26","raw":"2026-10-26"}}""", CallStatus.Unknown)]
    public async Task EventComposition_ShouldTypeTheDeadline_ThatEachSourcesReaderRecords(
        string reader,
        string evidence,
        CallStatus status)
    {
        using var provider = new ServiceCollection().AddLogging().AddScfdExtraction().AddOcharoEventContentSources().BuildServiceProvider();
        var node = JsonSerializer.SerializeToElement(new Dictionary<string, object?>
        {
            ["@context"] = "https://schema.org", ["@type"] = "Event", ["name"] = "Craft fair", ["startDate"] = "2026-11-25",
            [reader] = JsonElement.Parse(evidence),
        });
        var capture = new Capture
        {
            ExternalKey = "https://source.example/call", Url = "https://source.example/call",
            RequestUrl = "https://source.example/call", FinalUrl = "https://source.example/call",
            CapturedAtUtc = new DateTimeOffset(2026, 10, 1, 10, 0, 0, TimeSpan.Zero), Body = Encoding.UTF8.GetBytes(reader),
            ContentProjection = node.GetRawText(), Structured = [node],
        };

        var post = (await provider.GetRequiredService<IPostExtractor>().ExtractAsync(capture, new())).Should()
            .BeOfType<WoD.Sdk.Beta.Be.Foundation.Results.Result<PostEnvelope>.Success>().Subject.Value;

        var deadline = post.Dates.Should().ContainSingle(date => date.RoleType == DateRoleType.Deadline).Subject;
        deadline.Value.Should().Be("2026-10-26");
        deadline.Status.Should().Be(status);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Composition_ShouldNameMetasSignedMediaHosts(bool isCollector)
    {
        var services = new ServiceCollection();

        if (isCollector) services.AddScfdInstagram();
        else services.AddOcharoEventContentSources();

        using var provider = services.BuildServiceProvider();
        provider.GetServices<SignedMediaHosts>().SelectMany(hosts => hosts.Suffixes)
            .Should().Equal(".cdninstagram.com", ".fbcdn.net");
    }
}
