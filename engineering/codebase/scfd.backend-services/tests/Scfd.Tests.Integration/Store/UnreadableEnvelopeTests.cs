using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Npgsql;
using Scfd.Tests.Integration.Posts;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;

namespace Scfd.Tests.Integration.Store;

/// <summary>A search hit whose stored envelope cannot be read is left out and warned about by its post's id.</summary>
public sealed class UnreadableEnvelopeTests
{
    private const string Text = "A post whose stored envelope no reader understands.";

    [Fact]
    public async Task SearchHit_ShouldBeLeftOutWithOneWarningNamingThePost_WhenItsEnvelopeCannotBeRead()
    {
        await using var host = await PostHost.StartAsync();
        var capture = PostStoreTests.Capture(host, "unreadable", Text);
        var saved = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture,
            PostStoreTests.Envelope("Unreadable", Text))).ValueOrThrow();
        // Valid JSON the envelope cannot take: its dates are a list.
        await host.ScalarAsync<Guid>("UPDATE scfd.posts SET base = base || jsonb_build_object('dates', @text) WHERE id=@id RETURNING id",
            ("text", Text), ("id", saved.Post.Id));
        var linkId = await host.ScalarAsync<Guid>("SELECT id FROM scfd.post_links WHERE post_id=@id", ("id", saved.Post.Id));
        var logger = new FakeLogger<PostgresPostSearchRepository>();
        await using var database = NpgsqlDataSource.Create(host.ConnectionString);
        var repository = new PostgresPostSearchRepository(database, new ListingFieldMaps([]), logger);

        var hits = await repository.ReadCandidatesAsync(new PostSearchCriteria(),
            [new SearchMatch(saved.Post.Id, linkId, saved.Post.Revision, saved.Post.Id, 1, null)], CancellationToken.None);

        hits.Should().ContainSingle().Which.Hit.Should().BeNull();
        var record = logger.Collector.GetSnapshot().Should().ContainSingle().Which;
        record.Id.Id.Should().Be(1501);
        record.Level.Should().Be(LogLevel.Warning);
        record.GetStructuredStateValue("PostId").Should().Be(saved.Post.Id.ToString());
        record.Message.Should().NotContain(Text);
    }
}
