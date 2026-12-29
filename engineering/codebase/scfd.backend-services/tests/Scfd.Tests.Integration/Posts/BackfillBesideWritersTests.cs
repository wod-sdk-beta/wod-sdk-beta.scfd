using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Integration.Delivery;
using Scfd.Tests.Integration.PostExtraction;
using Scfd.Tests.Integration.Subjects;
using Scfd.Tests.Integration.Tagging;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace Scfd.Tests.Integration.Posts;

/// <summary>What the statements that queue many stored posts leave behind when posts are written beside them.</summary>
public sealed class BackfillBesideWritersTests
{
    private const string Title = "Tashkent Fashion Week";

    [Theory]
    [InlineData("backfill")]
    [InlineData("re-run")]
    [InlineData("selector")]
    public async Task Queueing_ShouldKeepTheExtractionOfANewText_WhenAPostChangesWhileItRuns(string by)
    {
        await using var host = await PostExtractionTests.StartAsync(true, services =>
        {
            services.AddScfdPostReprocessing();
            services.AddScfdSelectorDemand();
        }, PostExtractionTests.Want("event", "style-fashion"));
        host.Caller.Respond = request => ScriptedAiModelCaller.Answer(request.System == "Extract." ? PostExtractionTests.EventAnswer() : TagsHost.Answer());
        // A rival holds the rows of the posts around the changed one, so the statement waits before it from either end.
        var older = await SaveAsync(host, "older", "Another post.");
        var changed = await SaveAsync(host, "changed", "The second text.");
        await SaveAsync(host, "changed", "The first text.");
        var newer = await SaveAsync(host, "newer", "One more post.");
        await host.ExecuteAsync("DELETE FROM scfd.post_work; DELETE FROM scfd.post_extractions");
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand($"""
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before)
            SELECT id,'extract-event',sha256('x'),now(),now() FROM scfd.posts WHERE id IN ('{older}','{newer}')
            """, rival, held))
            await take.ExecuteNonQueryAsync();
        await using var beside = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();

        var queueing = Task.Run(() => QueueAsync(beside.ServiceProvider, by));
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        var writing = Task.Run(() => SaveOnceAsync(host, "changed", "The second text."));
        await UntilAsync(async () => writing.IsCompleted || await WaitersAsync(host.ConnectionString) == 2);
        await held.RollbackAsync();
        await Task.WhenAll(queueing, writing);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await PostExtractionTests.Extraction(host).ProcessDueAsync();

        (await host.ScalarAsync<long>($"""
            SELECT count(*) FROM scfd.posts p JOIN scfd.post_extractions e ON e.post_id=p.id AND e.status='done'
                AND e.content_hash={PostTagsContent.SqlHash("p.base")}
            WHERE p.id=@post AND p.base->>'text'='The second text.'
            """, ("post", changed))).Should().Be(1, "the text the post has now is extracted");
    }

    [Theory]
    [InlineData("tags backfill", 0)]
    [InlineData("tags re-run", 2)]
    public async Task Queueing_ShouldEndBesideAPageOfSeveralPosts_WhenItReachesThemInAnotherOrder(string by, int queued)
    {
        await using var host = await TagsHost.StartAsync(configure: services =>
        {
            services.AddScfdPostExtraction();
            services.AddScfdPostReprocessing();
        });
        // The backfill takes the newest post first, the re-run the one stored first: both reach #two before #one.
        foreach (string key in by == "tags re-run" ? new[] { "two", "one" } : ["one", "two"])
            await SaveOnceAsync(host, key, "The first text.");
        await using var page = await host.Scoped.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey).OpenConnectionAsync();
        await using var saving = await page.BeginTransactionAsync();
        await page.LockPostsAsync(saving, CancellationToken.None);
        await SaveOnPageAsync("one");
        await using var beside = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();

        var queueing = Task.Run(() => QueueAsync(beside.ServiceProvider, by));
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        await SaveOnPageAsync("two");
        await saving.CommitAsync();

        (await queueing).Should().Be(queued, "the page queued both new texts itself, and only a re-run asks for them whatever they say");
        (await host.ScalarAsync<long>($"""
            SELECT count(*) FROM scfd.post_work w JOIN scfd.posts p ON p.id=w.post_id AND w.content_hash={PostTagsContent.SqlHash("p.base")} WHERE p.base->>'text'='The second text.'
            """)).Should().Be(2);

        async Task SaveOnPageAsync(string key)
        {
            var posts = host.Scoped.GetRequiredService<ModulePostBroker>();
            const string text = "The second text.";
            var settings = await posts.ReadSettingsAsync(host.ContentSourceId, CancellationToken.None);
            (await posts.SaveCaptureAsync(page, saving, settings, host.ContentSourceId, null, new Capture
            {
                ExternalKey = key, Url = $"https://mstar.uz/{key}", RequestUrl = $"https://mstar.uz/{key}", FinalUrl = $"https://mstar.uz/{key}",
                CapturedAtUtc = host.Clock.GetUtcNow(), Body = "x"u8.ToArray(), ContentProjection = text, HttpStatus = 200, ContentType = "text/html",
            }, PostStoreTests.Envelope(Title + key, text), CancellationToken.None)).ValueOrThrow();
        }
    }

    [Theory]
    [InlineData("backfill", "extract-event")]
    [InlineData("re-run", "extract-event")]
    [InlineData("tags backfill", "post-tags")]
    public async Task Queueing_ShouldRestartAGivenUpPost_WhenOnlyItsPriceChangesWhileItRuns(string by, string kind)
    {
        await using var host = await PostExtractionTests.StartAsync(true, services =>
        {
            services.AddScfdPostReprocessing();
            services.AddScfdSelectorDemand();
        }, PostExtractionTests.Want("event", "style-fashion"));
        var post = await SaveOnceAsync(host, "show", "The only text.");
        if (kind != PostTagsConstants.WorkKind)
        {
            host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
            (await host.Tags.ProcessDueAsync()).Should().Be(1);
        }
        (await host.ScalarAsync<long>("WITH parked AS (UPDATE scfd.post_work SET not_before='infinity',attempts=12,last_error='badRequest' WHERE kind=@kind RETURNING 1) SELECT count(*) FROM parked",
            ("kind", kind))).Should().Be(1);
        await using var page = await host.Scoped.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey).OpenConnectionAsync();
        await using var saving = await page.BeginTransactionAsync();
        await page.LockPostsAsync(saving, CancellationToken.None);
        await using var beside = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();

        var queueing = Task.Run(() => QueueAsync(beside.ServiceProvider, by));
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        var posts = host.Scoped.GetRequiredService<ModulePostBroker>();
        var saved = (await posts.SaveCaptureAsync(page, saving, await posts.ReadSettingsAsync(host.ContentSourceId, CancellationToken.None),
            host.ContentSourceId, null, new Capture
            {
                ExternalKey = "show", Url = "https://mstar.uz/show", RequestUrl = "https://mstar.uz/show", FinalUrl = "https://mstar.uz/show",
                CapturedAtUtc = host.Clock.GetUtcNow(), Body = "priced"u8.ToArray(), ContentProjection = "priced", HttpStatus = 200, ContentType = "text/html",
            }, PostStoreTests.Envelope(Title, "The only text.") with { Prices = [new PostPrice { Amount = 100, Currency = "USD" }] }, CancellationToken.None)).ValueOrThrow();
        await saving.CommitAsync();

        (await queueing.WaitAsync(TimeSpan.FromSeconds(30))).Should().Be(1, "the operator asked for its text, which is the same one");
        (saved.Post.Id, saved.Post.Revision > 1).Should().Be((post, true));
        (await host.ScalarAsync<string>("SELECT attempts || ':' || (not_before='infinity') FROM scfd.post_work WHERE kind=@kind", ("kind", kind)))
            .Should().Be("0:false");
    }

    [Fact]
    public async Task SubjectsBackfill_ShouldKeepTheResolutionOfANewText_WhenAPostIsAnsweredAnewWhileItRuns()
    {
        await using var host = await SubjectsHost.StartAsync(options => options.Enabled = true);
        // A rival holds the rows of the posts around the changed one, so the statement waits before it from either end.
        var older = await AnswerAsync(host, "Navoi Book Fair");
        var changed = await AnswerAsync(host, Title);
        var newer = await AnswerAsync(host, "Samarkand Jazz Nights");
        await using var rival = new NpgsqlConnection(host.ConnectionString);
        await rival.OpenAsync();
        await using var held = await rival.BeginTransactionAsync();
        await using (var take = new NpgsqlCommand($"""
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before)
            SELECT id,'subject-resolve',sha256('x'),now(),now() FROM scfd.posts WHERE id IN ('{older}','{newer}')
            """, rival, held))
            await take.ExecuteNonQueryAsync();

        var queueing = Task.Run(() => QueueAsync(host.Scoped, "subjects backfill"));
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        var writing = Task.Run(async () =>
        {
            await AnswerAsync(host, Title, "The second text.");
            await QueueResolutionsAsync(host, changed);
        });
        await UntilAsync(async () => writing.IsCompleted || await WaitersAsync(host.ConnectionString) == 2);
        await held.RollbackAsync();
        await Task.WhenAll(queueing, writing);
        while (await host.Subjects().ProcessDueAsync() > 0) { }

        (await host.ScalarAsync<long>($"""
            SELECT count(*) FROM scfd.posts p JOIN scfd.subject_relations r ON r.post_id=p.id AND r.content_hash={PostTagsContent.SqlHash("p.base")}
            WHERE p.id=@post AND p.base->>'text'='The second text.'
            """, ("post", changed))).Should().Be(1, "the text the post has now is resolved");
    }

    [Fact]
    public async Task SubjectsBackfill_ShouldQueueEveryPost_WhenAWriterQueuesThemInAnotherOrder()
    {
        await using var host = await SubjectsHost.StartAsync(options => options.Enabled = true);
        // The backfill takes the post answered last first, so it reaches #two before #one.
        var one = await AnswerAsync(host, "one");
        var two = await AnswerAsync(host, "two");
        await using var writer = new NpgsqlConnection(host.ConnectionString);
        await writer.OpenAsync();
        await using var writing = await writer.BeginTransactionAsync();
        await writer.LockPostsAsync(writing, CancellationToken.None);
        await QueueResolutionAsync(writer, writing, one);

        var queueing = Task.Run(() => QueueAsync(host.Scoped, "subjects backfill"));
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        await QueueResolutionAsync(writer, writing, two);
        // A new price or image is another revision of the same text, and queues no resolution itself.
        await using (var revise = new NpgsqlCommand("UPDATE scfd.posts SET revision=revision+1", writer, writing))
            await revise.ExecuteNonQueryAsync();
        await writing.CommitAsync();

        (await queueing).Should().Be(2);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE kind='subject-resolve'")).Should().Be(2);
    }

    // Each row is a post whose answers do not follow the text it has and the mode its sources have at the end.
    private static readonly string Unanswered = $"""
        WITH current AS (SELECT p.id,p.base->>'title' AS title,{PostTagsContent.SqlHash("p.base")} AS hash,{PostgresPostTagsRepository.ModeSql} AS mode
            FROM scfd.posts p WHERE p.merged_into IS NULL AND p.purged_at IS NULL)
        SELECT ARRAY(SELECT 'no tags: '||title FROM current c WHERE mode='auto'
              AND NOT EXISTS(SELECT 1 FROM scfd.post_tags t WHERE t.post_id=c.id AND t.content_hash=c.hash AND t.status='done')
          UNION ALL SELECT 'no '||t.subject_type||': '||title FROM current c JOIN scfd.post_tags t ON t.post_id=c.id AND t.content_hash=c.hash AND t.status='done'
            WHERE mode='auto' AND t.subject_type IN ('event','listing') AND NOT EXISTS(SELECT 1 FROM scfd.post_extractions e
              WHERE e.post_id=c.id AND e.content_hash=c.hash AND e.use_case='extract-'||t.subject_type AND e.status='done')
          UNION ALL SELECT 'still queued: '||kind||' '||COALESCE(last_error,'-') FROM scfd.post_work)
        """;

    [Theory]
    [InlineData(1, 60)]
    [InlineData(2, 60)]
    [InlineData(3, 60)]
    public async Task Backfills_ShouldLeaveEveryPostAnsweredOnce_WhenPostsAreWrittenAndSettingsTurnBesideThem(int seed, int writes)
    {
        await using var host = await PostExtractionTests.StartAsync(true, services => services.AddScfdSelectorDemand(),
            PostExtractionTests.Want("event", "style-fashion"), PostExtractionTests.Want("listing", "real-estate"));
        host.Clock.AutoAdvanceAmount = TimeSpan.FromMilliseconds(50);
        Guid[] sources = [host.ContentSourceId, await host.ContentSourceAsync("other.uz")];
        host.Caller.Respond = request => ScriptedAiModelCaller.Answer(request.System == "Extract."
            ? request.User.Contains("flat", StringComparison.Ordinal) ? ModelAnswers.Listing() : PostExtractionTests.EventAnswer()
            : request.User.Contains("flat", StringComparison.Ordinal) ? TagsHost.Answer("listing", [new { node = "real-estate", primary = true }])
            : TagsHost.Answer(request.User.Contains("show", StringComparison.Ordinal) ? "event" : "other"));
        using var stopping = new CancellationTokenSource();
        var workers = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
        {
            while (!stopping.IsCancellationRequested)
                if (await WorkAsync(host) == 0)
                    await Task.Delay(5);
        })).ToList();

        // The modes turn while posts are written; then they stand, and one backfill of each kind runs beside more writes.
        await Task.WhenAll([.. Enumerable.Range(0, 3).Select(writer => WriteAsync(host, sources, new Random(seed * 100 + writer), writes / 3)), TurnModesAsync()]);
        await using var beside = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        await Task.WhenAll([.. Enumerable.Range(3, 3).Select(writer => WriteAsync(host, sources, new Random(seed * 100 + writer), writes / 3)),
            Task.Run(async () =>
            {
                await QueueAsync(beside.ServiceProvider, "tags backfill");
                await QueueAsync(beside.ServiceProvider, "backfill");
            })]);
        await stopping.CancelAsync();
        await Task.WhenAll(workers);
        while (await WorkAsync(host) > 0) { }

        (await host.ScalarAsync<string[]>(Unanswered)).Should().BeEmpty("seed {0}", seed);
        host.Caller.Requests.GroupBy(request => (request.System, request.User)).Where(asked => asked.Count() > 1).Should().BeEmpty("no text is paid for twice, seed {0}", seed);
        (await host.ScalarAsync<long>("SELECT count(DISTINCT use_case) FROM scfd.post_extractions WHERE status='done'")).Should().Be(2, "the seed reaches both extractions");

        async Task TurnModesAsync()
        {
            var random = new Random(seed);
            foreach (var mode in new[] { ModelProcessingModeType.Off, ModelProcessingModeType.Manual, ModelProcessingModeType.Off, ModelProcessingModeType.Auto })
            {
                (await ContentSourceRunControls.SetAsync(host.Scoped, sources[1], mode: mode)).ValueOrThrow();
                await Task.Delay(random.Next(100));
            }
        }
    }

    /// <summary>Lets a worker of its own scope take one batch of each kind; returns the rows it took.</summary>
    private static async Task<int> WorkAsync(TagsHost host)
    {
        await using var scope = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<IPostTagsBroker>().ProcessDueAsync()
            + await scope.ServiceProvider.GetRequiredService<IPostExtractionBroker>().ProcessDueAsync();
    }

    /// <summary>Makes random writes over eight links: captures, gone pages, merges and purges.</summary>
    private static async Task WriteAsync(TagsHost host, Guid[] sources, Random random, int writes)
    {
        await using var scope = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        for (int write = 0; write < writes; write++)
        {
            int link = random.Next(8), roll = random.Next(100);
            var stored = await host.ScalarAsync<Guid[]>("SELECT ARRAY(SELECT id FROM scfd.posts WHERE merged_into IS NULL ORDER BY id)");
            if (roll < 70 || stored.Length < 2)
            {
                string url = $"https://{(link % 2 == 0 ? "mstar.uz" : "other.uz")}/{link}", title = $"Number {link}";
                string text = new[] { "A show in the park.", "A flat for rent.", "A show in the hall.", "Nothing to see." }[random.Next(4)] + $" It is number {link}.";
                (await posts.SaveCaptureAsync(sources[link % 2], null, new Capture
                {
                    ExternalKey = $"{link}", Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = host.Clock.GetUtcNow(), Body = "x"u8.ToArray(),
                    ContentProjection = text, HttpStatus = 200, ContentType = "text/html",
                }, PostStoreTests.Envelope(title, text))).ValueOrThrow();
            }
            else if (roll < 80)
                await posts.ObserveLinkAsync(sources[link % 2], new LinkObservation { ExternalKey = $"{link}", SignalType = LinkSignalType.StrongNegative, Reason = "direct_410" });
            else if (roll < 88)
                await posts.MergeAsync(stored[random.Next(stored.Length)], stored[random.Next(stored.Length)]);
            else if (roll < 98)
            {
                var merges = await host.ScalarAsync<Guid[]>("SELECT ARRAY(SELECT id FROM scfd.post_merges WHERE undone_at IS NULL ORDER BY id)");
                if (merges.Length > 0) await posts.UnmergeAsync(merges[random.Next(merges.Length)]);
            }
            else
                await host.ExecuteAsync("UPDATE scfd.posts SET purged_at=now() WHERE id=@post", ("post", stored[random.Next(stored.Length)]));
        }
    }

    private static async Task<int> QueueAsync(IServiceProvider services, string by)
    {
        switch (by)
        {
            case "backfill":
                return (await services.GetRequiredService<IPostExtractionBroker>().BackfillAsync(new PostExtractionBackfillRequest())).ValueOrThrow();
            case "tags backfill":
                return (await services.GetRequiredService<IPostTagsBroker>().BackfillAsync(new PostTagsBackfillRequest())).ValueOrThrow();
            case "subjects backfill":
                return (await services.GetRequiredService<ISubjectBroker>().BackfillAsync(new SubjectBackfillRequest())).ValueOrThrow();
            case "selector":
                foreach (var hook in services.GetServices<ISelectorUpdateHook>())
                    await hook.OnUpdatedAsync(Guid.NewGuid(), null, CancellationToken.None);
                return 0;
            default:
                return (int)(await services.GetRequiredService<IPostReprocessingBroker>().RerunAsync(new PostRerunRequest
                {
                    ShouldIncludeAllContentSources = true, UseCases = [by == "re-run" ? PostExtractionConstants.EventUseCase : PostTagsConstants.UseCase],
                })).ValueOrThrow().Queued;
        }
    }

    /// <summary>Saves a text of a post with the event answer it has; nothing resolves it.</summary>
    private static async Task<Guid> AnswerAsync(TagsHost host, string name, string text = "The first text.")
    {
        var post = await host.PostAsync(name.Replace(' ', '-'), text);
        await host.ExtractAsync(post, "extract-event", SubjectsHost.Event(name), "style-fashion");

        return post;
    }

    /// <summary>Queues the resolution of a post's present text as its stored answer does.</summary>
    private static async Task QueueResolutionsAsync(TagsHost host, Guid post)
    {
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await connection.LockPostsAsync(transaction, CancellationToken.None);
        await QueueResolutionAsync(connection, transaction, post);
        await transaction.CommitAsync();
    }

    private static async Task QueueResolutionAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid post)
    {
        await using var read = new NpgsqlCommand($"SELECT {PostTagsContent.SqlHash("p.base")} FROM scfd.posts p WHERE p.id='{post}'", connection, transaction);
        var hash = (byte[])(await read.ExecuteScalarAsync())!;
        (await PostgresSubjectRepository.QueueAsync(connection, transaction, post, hash, DateTimeOffset.UnixEpoch, null, force: false, CancellationToken.None))
            .Should().Be(1);
    }

    /// <summary>Saves a post and lets both passes answer it.</summary>
    private static async Task<Guid> SaveAsync(TagsHost host, string key, string text)
    {
        var post = await SaveOnceAsync(host, key, text);
        await host.Tags.ProcessDueAsync();
        await PostExtractionTests.Extraction(host).ProcessDueAsync();

        return post;
    }

    private static async Task<Guid> SaveOnceAsync(TagsHost host, string key, string text)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));

        return (await host.SaveAsync(key, Title, text)).Post.Id;
    }

    private static Task<long> WaitersAsync(string connectionString) => ContentPackages.ContentStoreProbe.ScalarAsync<long>(connectionString,
        "SELECT count(*) FROM pg_stat_activity WHERE datname=current_database() AND wait_event_type='Lock'");

    private static async Task UntilAsync(Func<Task<bool>> isReached)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        while (!await isReached())
            await Task.Delay(10, deadline.Token);
    }
}
