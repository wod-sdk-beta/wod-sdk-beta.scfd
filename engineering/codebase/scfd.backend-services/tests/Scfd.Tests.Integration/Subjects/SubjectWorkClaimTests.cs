using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Integration.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using static Scfd.Tests.Integration.Subjects.SubjectsHost;

namespace Scfd.Tests.Integration.Subjects;

/// <summary>The subject-resolve queue under concurrent workers: claims never overlap, a re-queue survives.</summary>
public sealed class SubjectWorkClaimTests
{
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(2);

    [Fact]
    public async Task Claim_ShouldGiveEachRowToOneWorker_WhenSixWorkersClaimAtOnce()
    {
        await using var host = await SubjectsHost.StartAsync();
        var posts = new List<Guid>();
        for (int i = 0; i < 12; i++)
            posts.Add(await host.PostAsync($"p{i}", $"Post {i}"));
        var now = host.Clock.GetUtcNow();
        for (int i = 0; i < posts.Count; i++)
            await QueueAsync(host, posts[i], await HashAsync(host, posts[i]), now);

        var claims = await RaceAsync(host, workers: 6, now, batch: 3);

        var claimed = claims.Select(claim => claim.PostId).ToList();
        claimed.Should().HaveCount(12);
        claimed.Should().OnlyHaveUniqueItems();
        claimed.Should().BeEquivalentTo(posts);
        (await host.ScalarAsync<int>("SELECT max(attempts) FROM scfd.post_work WHERE kind='subject-resolve'")).Should().Be(1);
    }

    [Fact]
    public async Task Claim_ShouldGiveOneRowToExactlyOneWorker_WhenWorkersRaceForIt()
    {
        await using var host = await SubjectsHost.StartAsync();
        var post = await host.PostAsync("p1", "Post one");
        var now = host.Clock.GetUtcNow();
        await QueueAsync(host, post, await HashAsync(host, post), now);

        var claims = await RaceAsync(host, workers: 6, now, batch: 1);

        claims.Should().ContainSingle().Which.PostId.Should().Be(post);
        (await host.ScalarAsync<int>("SELECT attempts FROM scfd.post_work WHERE post_id=@post AND kind='subject-resolve'", ("post", post)))
            .Should().Be(1);
    }

    [Fact]
    public async Task Settle_ShouldKeepARowRequeuedForTheSameContent_WhileItWasClaimed()
    {
        await using var host = await SubjectsHost.StartAsync();
        var post = await host.PostAsync("p1", "Post one");
        var now = host.Clock.GetUtcNow();
        var hash = await HashAsync(host, post);
        var run = Guid.NewGuid();
        await QueueAsync(host, post, hash, now);
        (await QueueAsync(host, post, hash, now)).Should().Be(0, "an automatic same-content re-queue changes no waiting row");
        var claim = (await ClaimAsync(host, "w1", now)).Should().ContainSingle().Which;

        (await QueueAsync(host, post, hash, now.AddSeconds(1))).Should().Be(1, "the worker may have read the post before this answer");
        (await QueueAsync(host, post, hash, now.AddSeconds(2), run)).Should().Be(1, "a re-run re-arms the claimed row");
        (await RowAsync(host, post)).Should().Be($"{run}:0:w1:", "the lease stays with its worker");

        await PostgresPostWorkRepository.SettleAsync(Data(host), claim, null, null, CancellationToken.None);

        (await RowAsync(host, post)).Should().Be($"{run}:0::", "the re-queued row survives the earlier claim's settle, released");

        var next = (await ClaimAsync(host, "w2", now.AddSeconds(3))).Should().ContainSingle().Which;
        next.PostId.Should().Be(post);
        await PostgresPostWorkRepository.SettleAsync(Data(host), next, null, null, CancellationToken.None);

        (await CountAsync(host)).Should().Be(0);
    }

    [Fact]
    public async Task Requeue_ShouldResetAWaitingRowsBackoffAndStampTheRun_ForARerun()
    {
        await using var host = await SubjectsHost.StartAsync();
        var post = await host.PostAsync("p1", "Post one");
        var now = host.Clock.GetUtcNow();
        var hash = await HashAsync(host, post);
        var run = Guid.NewGuid();
        await QueueAsync(host, post, hash, now);
        var claim = (await ClaimAsync(host, "w1", now)).Should().ContainSingle().Which;
        await PostgresPostWorkRepository.SettleAsync(Data(host), claim, now.AddDays(1), "Boom", CancellationToken.None);

        (await RowAsync(host, post)).Should().Be(":1::Boom");

        (await QueueAsync(host, post, hash, now.AddMinutes(1), run)).Should().Be(1);

        (await host.ScalarAsync<bool>("""
            SELECT not_before=@at AND attempts=0 AND last_error IS NULL AND run_id=@run FROM scfd.post_work WHERE post_id=@post AND kind='subject-resolve'
            """, ("at", now.AddMinutes(1)), ("run", run), ("post", post))).Should().BeTrue("a re-run's re-queue drops the backoff and stamps the run");
        (await ClaimAsync(host, "w2", now.AddMinutes(2))).Should().ContainSingle();
    }

    [Fact]
    public async Task Settle_ShouldLeaveARowAnotherWorkerReclaimed_AfterTheLeaseRanOut()
    {
        await using var host = await SubjectsHost.StartAsync();
        var post = await host.PostAsync("p1", "Post one");
        var now = host.Clock.GetUtcNow();
        await QueueAsync(host, post, await HashAsync(host, post), now);
        var w1 = (await ClaimAsync(host, "w1", now)).Should().ContainSingle().Which;
        var w2 = (await ClaimAsync(host, "w2", now + Lease + TimeSpan.FromSeconds(1))).Should().ContainSingle().Which;
        w2.PostId.Should().Be(post);

        await PostgresPostWorkRepository.SettleAsync(Data(host), w1, null, null, CancellationToken.None);

        (await RowAsync(host, post)).Should().Be(":2:w2:", "the late settle neither deletes nor releases another worker's claim");

        await PostgresPostWorkRepository.SettleAsync(Data(host), w1, now.AddDays(1), "Late", CancellationToken.None);

        (await RowAsync(host, post)).Should().Be(":2:w2:");
        (await host.ScalarAsync<bool>("SELECT not_before=@at FROM scfd.post_work WHERE post_id=@post AND kind='subject-resolve'",
            ("at", now), ("post", post))).Should().BeTrue("the late failure sets no retry time");
        (await ClaimAsync(host, "w3", now + Lease + TimeSpan.FromSeconds(2))).Should().BeEmpty("w2 holds the row");

        await PostgresPostWorkRepository.SettleAsync(Data(host), w2, null, null, CancellationToken.None);

        (await CountAsync(host)).Should().Be(0);
    }

    [Fact]
    public async Task Queue_ShouldIgnoreAnAnswerForOlderText_WhenTheCurrentTextIsAlreadyQueued()
    {
        await using var host = await SubjectsHost.StartAsync(options => options.Enabled = true);
        var post = await host.PostAsync("fw", "old text");
        byte[] old = await HashAsync(host, post);
        await host.PostAsync("fw", "new text");
        await host.ExtractAsync(post, "extract-event", Event("Navoi Book Fair", null, [Run("2026-12-20")]), "style-fashion");
        var now = host.Clock.GetUtcNow();

        (await QueueAsync(host, post, await HashAsync(host, post), now)).Should().Be(1);
        (await QueueAsync(host, post, old, now.AddSeconds(1))).Should().Be(0, "the late answer is about text the post no longer has");

        (await host.Subjects().ProcessDueAsync()).Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_relations WHERE post_id=@post", ("post", post))).Should().Be(1);
        (await CountAsync(host)).Should().Be(0);
    }

    private static NpgsqlDataSource Data(TagsHost host)
    {
        return host.Scoped.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
    }

    /// <summary>Reads the hash of a post's current title and text, the only one the queue takes.</summary>
    private static Task<byte[]> HashAsync(TagsHost host, Guid postId)
    {
        return host.ScalarAsync<byte[]>($"SELECT {PostTagsContent.SqlHash("p.base")} FROM scfd.posts p WHERE p.id=@post", ("post", postId));
    }

    private static async Task<int> QueueAsync(
        TagsHost host,
        Guid postId,
        byte[] hash,
        DateTimeOffset now,
        Guid? runId = null)
    {
        await using var connection = await Data(host).OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        int queued = await PostgresSubjectRepository.QueueAsync(connection, transaction, postId, hash, now, runId, force: false, CancellationToken.None);
        await transaction.CommitAsync();
        return queued;
    }

    private static Task<IReadOnlyList<PostWorkClaim>> ClaimAsync(
        TagsHost host,
        string owner,
        DateTimeOffset now,
        int batch = 1)
    {
        return PostgresPostWorkRepository.ClaimAsync(Data(host), [SubjectConstants.WorkKind], owner, now, Lease, batch, CancellationToken.None);
    }

    /// <summary>Releases <paramref name="workers"/> claimers from one gate together and returns every claim.</summary>
    private static async Task<List<PostWorkClaim>> RaceAsync(
        TagsHost host,
        int workers,
        DateTimeOffset now,
        int batch)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var claimers = Enumerable.Range(0, workers).Select(n => Task.Run(async () =>
        {
            await gate.Task;
            return await ClaimAsync(host, $"worker-{n}", now, batch);
        })).ToArray();
        gate.SetResult();

        return [.. (await Task.WhenAll(claimers)).SelectMany(claims => claims)];
    }

    private static Task<string> RowAsync(TagsHost host, Guid postId)
    {
        return host.ScalarAsync<string>("""
            SELECT COALESCE(run_id::text,'') || ':' || attempts || ':' || COALESCE(lease_owner,'') || ':' || COALESCE(last_error,'')
            FROM scfd.post_work WHERE post_id=@post AND kind='subject-resolve'
            """, ("post", postId));
    }

    private static Task<long> CountAsync(TagsHost host)
    {
        return host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE kind='subject-resolve'");
    }
}
