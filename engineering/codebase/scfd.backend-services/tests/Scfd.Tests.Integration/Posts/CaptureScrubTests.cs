using AwesomeAssertions;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;

namespace Scfd.Tests.Integration.Posts;

[Collection("Post delivery transactions")]
public sealed class CaptureScrubTests
{
    private const string State = """
        SELECT concat_ws(' ', (body_inline IS NULL)::text, scrub_reason, (octet_length(raw_hash))::text,
            (octet_length(content_hash))::text, (body_bytes > 0)::text)
        FROM scfd.captures
        """;

    [Fact]
    public async Task Run_ShouldClearTheBodyAndKeepTheRowAndItsHashes_OnlyOnceTheCaptureExpires()
    {
        await using var host = await PostHost.StartAsync();
        var capture = PostStoreTests.Capture(host, "scrub", "A source post whose body expires after sixty days.");
        var saved = (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture,
            PostStoreTests.Envelope("Scrub", capture.ContentProjection))).ValueOrThrow();
        await using var dataSource = NpgsqlDataSource.Create(host.ConnectionString);
        var expiry = capture.CapturedAtUtc.AddDays(60);

        (await PostgresLinkRepository.ScrubExpiredCaptureRangeAsync(dataSource, expiry.AddSeconds(-1), 10, CancellationToken.None)).Should().Be(0);
        (await host.ScalarAsync<string>(State)).Should().Be("false 32 32 true");

        (await PostgresLinkRepository.ScrubExpiredCaptureRangeAsync(dataSource, expiry, 10, CancellationToken.None)).Should().Be(1);
        (await PostgresLinkRepository.ScrubExpiredCaptureRangeAsync(dataSource, expiry.AddDays(1), 10, CancellationToken.None)).Should().Be(0);

        (await host.ScalarAsync<string>(State)).Should().Be("true expired 32 32 true");
        (await host.ScalarAsync<bool>("SELECT scrubbed_at = @at FROM scfd.captures", ("at", expiry))).Should().BeTrue();
        (await host.Posts.GetPostAsync(saved.Post.Id)).ValueOrThrow().Links.Should().ContainSingle();
    }

    [Fact]
    public async Task Run_ShouldLeaveACaptureThatHoldsNoBody_HoweverLongExpired()
    {
        await using var host = await PostHost.StartAsync();
        var capture = PostStoreTests.Capture(host, "bodyless", "A source post whose policy keeps no body of it.");
        (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture,
            PostStoreTests.Envelope("Bodyless", capture.ContentProjection))).ValueOrThrow();
        await using var dataSource = NpgsqlDataSource.Create(host.ConnectionString);
        await using (var clear = dataSource.CreateCommand("UPDATE scfd.captures SET body_inline = NULL"))
            await clear.ExecuteNonQueryAsync();

        (await PostgresLinkRepository.ScrubExpiredCaptureRangeAsync(dataSource, capture.CapturedAtUtc.AddDays(400), 10, CancellationToken.None)).Should().Be(0);

        (await host.ScalarAsync<bool>("SELECT scrubbed_at IS NULL AND scrub_reason IS NULL FROM scfd.captures")).Should().BeTrue();
    }

    [Fact]
    public async Task Run_ShouldSkipACaptureAnotherHostHolds_AndTakeNoMoreThanItsBatch()
    {
        await using var host = await PostHost.StartAsync();
        foreach (var key in new[] { "first", "second", "third" })
        {
            var capture = PostStoreTests.Capture(host, key, $"The {key} source post, long enough to stand apart from the others.");
            (await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture,
                PostStoreTests.Envelope(key, capture.ContentProjection))).ValueOrThrow();
            host.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        await using var dataSource = NpgsqlDataSource.Create(host.ConnectionString);
        var due = host.Clock.GetUtcNow().AddDays(61);
        await using var holder = await dataSource.OpenConnectionAsync();
        await using var held = await holder.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("SELECT id FROM scfd.captures ORDER BY expires_at LIMIT 1 FOR UPDATE", holder, held))
            await hold.ExecuteScalarAsync();

        (await PostgresLinkRepository.ScrubExpiredCaptureRangeAsync(dataSource, due, 1, CancellationToken.None)).Should().Be(1);
        (await PostgresLinkRepository.ScrubExpiredCaptureRangeAsync(dataSource, due, 10, CancellationToken.None)).Should().Be(1);
        await held.RollbackAsync();
        (await PostgresLinkRepository.ScrubExpiredCaptureRangeAsync(dataSource, due, 10, CancellationToken.None)).Should().Be(1);
    }
}
