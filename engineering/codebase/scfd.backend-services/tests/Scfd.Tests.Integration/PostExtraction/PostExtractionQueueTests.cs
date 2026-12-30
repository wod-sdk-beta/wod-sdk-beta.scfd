using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Npgsql;
using Scfd.Tests.Integration.Budget;
using Scfd.Tests.Integration.Delivery;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Integration.PostExtraction;

/// <summary>The extraction queue: which row a worker settles, when a failed row returns and how often it is paid.</summary>
public sealed class PostExtractionQueueTests
{
    private const string Kind = PostExtractionConstants.EventUseCase;
    private const string Text = "Moda haftaligi 12-14 dekabr kunlari bo'ladi. Kirish 50 000 so'm. Ro'yxatdan o'tish 1 dekabrgacha.";

    [Fact]
    public async Task Process_ShouldBackOffWithTheErrorsNameAndLogNoText_WhenTheAnswerCannotBeStored()
    {
        var logs = new RecordedLogs();
        await using var host = await PostExtractionTests.StartAsync(true, services => services.AddSingleton<ILoggerProvider>(logs),
            PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        // PostgreSQL refuses a NUL character in jsonb and quotes the text around it in its error.
        var answer = JsonNode.Parse(PostExtractionTests.EventAnswer())!.AsObject();
        answer["name"]!["original"] = "Moda haftaligi 12-14 dekabr\0";
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(answer.ToJsonString());

        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);

        (await RowAsync(host, post)).Should().Be("1:PostgresException:free:waiting");
        host.Clock.Advance(TimeSpan.FromMinutes(14));
        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(0, "the first wait is 15 minutes");
        host.Clock.Advance(TimeSpan.FromMinutes(2));
        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);
        host.Clock.Advance(TimeSpan.FromMinutes(29));
        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(0, "the second wait is 30 minutes");
        (await RowAsync(host, post)).Should().Be("2:PostgresException:free:waiting");
        host.Caller.Requests.Should().HaveCount(2, "tagging and extraction were each paid for once");
        logs.Text.Should().Contain("Post extraction extract-event failed for post").And.NotContain("12-14 dekabr").And.NotContain("Moda haftaligi");
    }

    [Fact]
    public async Task Process_ShouldLogWithinTheClaimsIds_WhenAnExtractionFails()
    {
        var logs = new FakeLogCollector();
        await using var host = await PostExtractionTests.StartAsync(true,
            services => services.AddSingleton<ILoggerProvider>(new FakeLoggerProvider(logs)), PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        // The NUL character makes the store refuse the answer, which fails the claim.
        var answer = JsonNode.Parse(PostExtractionTests.EventAnswer())!.AsObject();
        answer["name"]!["original"] = "a\0";
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(answer.ToJsonString());

        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);

        var failed = logs.GetSnapshot().Should().ContainSingle(record => record.Id.Id == 1405).Which;
        failed.Scopes.OfType<IReadOnlyDictionary<string, object?>>().Should().ContainSingle()
            .Which.Should().Contain("PostId", post).And.ContainKeys("ReprocessingRunId", "LeaseOwner");
    }

    [Fact]
    public async Task Process_ShouldAskTheModelAnewOncePerWait_WhenTheLastAnswerWasInvalid()
    {
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused());

        for (int attempt = 1; attempt <= 2; attempt++)
        {
            (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);
            (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(0);
            host.Caller.Requests.Should().HaveCount(1 + attempt, "one wait costs one call");
            (await RowAsync(host, post)).Should().Be($"{attempt}:answerInvalid:free:waiting");
            host.Clock.Advance(TimeSpan.FromDays(1.1));
        }

        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(PostExtractionTests.EventAnswer());
        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);

        host.Caller.Requests.Should().HaveCount(4);
        (await host.ScalarAsync<string>("SELECT status FROM scfd.post_extractions WHERE post_id=@post", ("post", post))).Should().Be("done");
        (await RowAsync(host, post)).Should().Be("none");
    }

    [Theory]
    [InlineData("answerInvalid")]
    [InlineData("schemaInvalid")]
    [InlineData("providerFailed")]
    public async Task Process_ShouldAskThreeTimesInAll_WhenTheAnswerStaysInvalid(string reason)
    {
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        host.Caller.Respond = _ => reason switch
        {
            "answerInvalid" => ScriptedAiModelCaller.Answer(Refused()),
            "schemaInvalid" => ScriptedAiModelCaller.Answer("{}"),
            // The model spent its whole output budget and answered with no text.
            _ => ScriptedAiModelCaller.Error(AiErrorKind.InvalidResponse) with { OutputTokens = 1024 },
        };

        await PassDaysAsync(host, 60);

        Asked(host).Should().Be(3);
        (await AnswerAsync(host, post)).Should().Be($"failed:{reason}");
        (await RowAsync(host, post)).Should().Be("none");

        // A backfill queues the failed text again, and so does a save that changes other fields.
        (await PostExtractionTests.Extraction(host).BackfillAsync(new PostExtractionBackfillRequest())).ValueOrThrow().Should().Be(1);
        await PassDaysAsync(host, 1);
        await SaveAsync(host, "fw", Text, new PostPrice { Amount = 5m, Currency = "USD", RoleType = PriceRoleType.Listed });
        (await RowAsync(host, post)).Should().Be("0:-:free:due");
        await PassDaysAsync(host, 1);

        Asked(host).Should().Be(3, "the text had its three answers, whatever the revision");
        (await AnswerAsync(host, post)).Should().Be($"failed:{reason}");
        (await RowAsync(host, post)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldNotCountAnOutage_WhenTheAnswerStaysInvalid()
    {
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(Refused()), ScriptedAiModelCaller.Error(AiErrorKind.Unavailable),
            ScriptedAiModelCaller.Error(AiErrorKind.Timeout));
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused());

        await PassDaysAsync(host, 60);

        Asked(host).Should().Be(5, "three answers and two outages");
        (await AnswerAsync(host, post)).Should().Be("failed:answerInvalid");
        (await RowAsync(host, post)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldParkARowThatKeepsFailing_UntilAnOperatorQueuesItAgain()
    {
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        host.Caller.Respond = _ => ScriptedAiModelCaller.Error(AiErrorKind.BadRequest);

        await PassDaysAsync(host, 20);

        Asked(host).Should().Be(12, "the twelfth failure parks the row");
        (await RowAsync(host, post)).Should().Be("12:badRequest:free:waiting");

        (await PostExtractionTests.Extraction(host).BackfillAsync(new())).ValueOrThrow().Should().Be(1);

        (await RowAsync(host, post)).Should().Be("0:-:free:due");
    }

    [Fact]
    public async Task Process_ShouldAskAgain_WhenTheTextChangedAfterItsLastInvalidAnswer()
    {
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused());
        await PassDaysAsync(host, 10);
        Asked(host).Should().Be(3);

        await SaveAsync(host, "fw", $"{Text} Yangi.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        await PassDaysAsync(host, 10);

        Asked(host).Should().Be(6, "the new text has its own three");
        (await RowAsync(host, post)).Should().Be("none");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Process_ShouldNotPayAgainForAText_WhenThePostGoesBackAndForthBetweenTwo(bool isAskedByAnOperator)
    {
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"));
        host.Caller.Respond = request => ScriptedAiModelCaller.Answer(request.System == "Extract." ? Refused() : TagsHost.Answer());
        // An operator's direct tagging under a manual source marks the extraction as asked for, with no re-run behind it.
        await SetModeAsync(host, isAskedByAnOperator ? ModelProcessingModeType.Manual : ModelProcessingModeType.Auto);
        var post = (await SaveAsync(host, "fw", Text)).Post.Id;
        (await host.Tags.RunAsync(post)).ValueOrThrow().Status.Should().Be(ExtractionStatus.Done);
        (await host.ScalarAsync<bool>("SELECT is_explicit FROM scfd.post_work WHERE kind='extract-event'")).Should().Be(isAskedByAnOperator);
        await SetModeAsync(host, ModelProcessingModeType.Auto);
        await PassDaysAsync(host, 1);

        // Each text is asked about once per turn, so no turn alone reaches the cap.
        for (int turn = 0; turn < 5; turn++)
            foreach (var text in new[] { $"{Text} Yangi.", Text })
            {
                await SaveAsync(host, "fw", text);
                await host.Tags.ProcessDueAsync();
                await PassDaysAsync(host, 1);
            }

        Asked(host).Should().Be(6, "each of the two texts has its own three");
        (await RowAsync(host, post)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldAskNothing_WhenWorkersDiedBeforeTheyStoredTheLastInvalidAnswer()
    {
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused());
        // A dry run logs its answer and stores nothing, as a worker that dies after the call does.
        for (int death = 0; death < 3; death++)
            (await PostExtractionTests.Extraction(host).RunAsync(post, dryRun: true)).ValueOrThrow().Status.Should().Be(ExtractionStatus.Failed);

        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);

        Asked(host).Should().Be(3, "the log holds the answers that no worker stored");
        (await RowAsync(host, post)).Should().Be("none");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Process_ShouldPayEachRouteOncePerWait_AndHoldItsRowThroughTheLongestOne(int routes)
    {
        // The lease outlasts one route's call and no more.
        await using var host = await PostExtractionTests.StartAsync(true, services => services.Configure<PostExtractionOptions>(options =>
        {
            options.Models = [.. Enumerable.Range(1, routes).Select(route => $"anthropic/m{route}")];
            options.LeaseDuration = PostTagsQueueTests.LongestRoute + TimeSpan.FromSeconds(1);
            options.MaxInvalidAnswers = 10;
        }), PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        await PostTagsQueueTests.PriceAsync(host, routes);
        int taken = 0;
        // The last route's answer passes the schema and is logged; every route before it misses the schema.
        host.Caller.Respond = request =>
        {
            host.Clock.Advance(PostTagsQueueTests.LongestRoute);
            taken += ClaimAsync(host, "second").GetAwaiter().GetResult().Count;
            return ScriptedAiModelCaller.Answer(request.Model.Model == $"m{routes}" ? Refused() : "{}", inputTokens: 1000, outputTokens: 0);
        };

        await PostExtractionTests.Extraction(host).ProcessDueAsync();
        host.Clock.Advance(TimeSpan.FromHours(1));
        await PostExtractionTests.Extraction(host).ProcessDueAsync();

        taken.Should().Be(0, "the lease is renewed before each route");
        Asked(host).Should().Be(2 * routes, "a logged answer is asked for anew on its own route only");
        (await PostExtractionTests.Extraction(host).RunAsync(post, dryRun: true)).ValueOrThrow().CostMicroUsd
            .Should().Be(routes * 1000, "a wait's cost is that of every route it asked");
    }

    [Fact]
    public async Task Process_ShouldKeepAskingTheOtherRoutes_WhenTheFirstOneUsedUpTheInvalidAnswers()
    {
        await using var host = await PostExtractionTests.StartAsync(true, services => services.Configure<PostExtractionOptions>(options =>
        {
            options.Models = ["anthropic/m1", "anthropic/m2", "anthropic/m3"];
            options.MaxInvalidAnswers = 3;
        }), PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        host.Caller.Respond = request => request.Model.Model == "m1" ? ScriptedAiModelCaller.Answer(Refused())
            : ScriptedAiModelCaller.Error(AiErrorKind.Unavailable);

        await PassDaysAsync(host, 5);

        Asked(host).Should().Be(3 + 2 + 2, "an answer that passes the schema ends its wait, so the other two come after the third");

        host.Caller.Respond = request => ScriptedAiModelCaller.Answer(request.Model.Model == "m3" ? PostExtractionTests.EventAnswer() : Refused());
        await PassDaysAsync(host, 2);

        (await host.ScalarAsync<string>("SELECT status || ':' || model FROM scfd.post_extractions WHERE post_id=@post", ("post", post)))
            .Should().Be("done:anthropic/m3");
        Asked(host).Should().Be(3 + 2 + 2 + 2, "one more answer from each of the two");
        (await RowAsync(host, post)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldLeaveAnotherWorkersClaim_WhenItsOwnLeaseRanOut()
    {
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        host.Caller.Respond = _ =>
        {
            host.Clock.Advance(new PostExtractionOptions().LeaseDuration + TimeSpan.FromSeconds(1));
            ClaimAsync(host, "second").GetAwaiter().GetResult().Should().ContainSingle();
            return ScriptedAiModelCaller.Answer(PostExtractionTests.EventAnswer());
        };

        await PostExtractionTests.Extraction(host).ProcessDueAsync();

        (await RowAsync(host, post)).Should().Be("2:-:second:due", "the late answer neither removes nor releases the second worker's row");
    }

    [Fact]
    public async Task Process_ShouldAskNothing_WhenItLostTheRowWhileItWaitedForTheLimit()
    {
        var budget = new WaitingBudget();
        await using var host = await PostExtractionTests.StartAsync(true, services => services.AddSingleton<IProcessingBudget>(budget),
            PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        budget.Wait = async () =>
        {
            host.Clock.Advance(new PostExtractionOptions().LeaseDuration + TimeSpan.FromSeconds(1));
            (await ClaimAsync(host, "second")).Should().ContainSingle();
        };

        await PostExtractionTests.Extraction(host).ProcessDueAsync();

        Asked(host).Should().Be(0, "the second worker asks from here on");
        (await RowAsync(host, post)).Should().Be("2:-:second:due");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_extractions")).Should().Be(0, "nothing was asked, so there is no answer to store");
    }

    [Fact]
    public async Task Process_ShouldPayEachPostOnce_WhenABatchOutlivesItsLease()
    {
        await using var host = await PostExtractionTests.StartAsync(true,
            services => services.Configure<PostExtractionOptions>(options => options.LeaseDuration = TimeSpan.FromMinutes(2)),
            PostExtractionTests.Want("event", "style-fashion"));
        for (int index = 0; index < 4; index++)
            await TaggedAsync(host, $"fw{index}");
        await using var other = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        int calls = 0;
        // Every call takes 80 seconds and fails; the second worker comes during the second, 40 seconds after the batch's lease ended.
        host.Caller.Respond = _ =>
        {
            if (++calls <= 2)
                host.Clock.Advance(TimeSpan.FromSeconds(80));
            if (calls == 2)
                other.ServiceProvider.GetRequiredService<IPostExtractionBroker>().ProcessDueAsync().GetAwaiter().GetResult().Should().Be(2);
            return ScriptedAiModelCaller.Error(AiErrorKind.Timeout);
        };

        await PostExtractionTests.Extraction(host).ProcessDueAsync();

        calls.Should().Be(4);
    }

    [Fact]
    public async Task Run_ShouldLeaveARowAWorkerHolds_AndSettleAWaitingOne()
    {
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"));
        var held = await TaggedAsync(host, "held");
        (await ClaimAsync(host, "worker")).Should().ContainSingle();
        var waiting = await TaggedAsync(host, "waiting");
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(PostExtractionTests.EventAnswer());

        (await PostExtractionTests.Extraction(host).RunAsync(held)).ValueOrThrow().IsStored.Should().BeTrue();
        (await PostExtractionTests.Extraction(host).RunAsync(waiting)).ValueOrThrow().IsStored.Should().BeTrue();

        (await RowAsync(host, held)).Should().Be("1:-:worker:due", "the worker settles its own row");
        (await RowAsync(host, waiting)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldRemoveAWaitingRowUnasked_WhenNoPairWantsItAnyMore()
    {
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        (await RowAsync(host, post)).Should().Be("0:-:free:due");
        Wanted(host).Clear();

        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);

        Asked(host).Should().Be(0);
        (await RowAsync(host, post)).Should().Be("none");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_extractions")).Should().Be(0);
    }

    [Fact]
    public async Task Process_ShouldExtractARowItHolds_WhenAnOperatorAsksForItsPairAgain()
    {
        var pair = PostExtractionTests.Want("listing", "real-estate");
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"), pair);
        await TaggedAsync(host, "fw");
        var flat = await TaggedFlatAsync(host);
        Wanted(host).Remove(pair).Should().BeTrue();
        // The worker holds both rows and asks about the show; meanwhile the operator wants flats again.
        host.Caller.Respond = _ =>
        {
            host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(ModelAnswers.Listing());
            Wanted(host).Add(pair);

            return ScriptedAiModelCaller.Answer(PostExtractionTests.EventAnswer());
        };

        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(2);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_extractions WHERE post_id=@post AND status='done'", ("post", flat))).Should().Be(1);
    }

    [Fact]
    public async Task Process_ShouldLeaveTheRowQueued_WhenABackfillAsksForItWhileItIsRemovedAsUnwanted()
    {
        const long gate = 4711;
        var pair = PostExtractionTests.Want("listing", "real-estate");
        await using var host = await PostExtractionTests.StartAsync(pair);
        var flat = await TaggedFlatAsync(host);
        Wanted(host).Clear();
        // The worker's removal stops at its start, after it read the pairs under the row's lock.
        await using var holder = new NpgsqlConnection(host.ConnectionString);
        await holder.OpenAsync();
        await using (var hold = new NpgsqlCommand($"""
            CREATE FUNCTION wait_at_gate() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN PERFORM pg_advisory_xact_lock({gate}); RETURN NULL; END';
            CREATE TRIGGER wait_at_gate BEFORE DELETE ON scfd.post_work FOR EACH STATEMENT EXECUTE FUNCTION wait_at_gate();
            SELECT pg_advisory_lock({gate})
            """, holder))
            await hold.ExecuteNonQueryAsync();
        await using var other = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();

        var processing = PostExtractionTests.Extraction(host).ProcessDueAsync();
        await PostsLock.WaitForWaitersAsync(host.ConnectionString, 1);
        Wanted(host).Add(pair);
        var backfilling = other.ServiceProvider.GetRequiredService<IPostExtractionBroker>().BackfillAsync(new PostExtractionBackfillRequest());
        await Task.WhenAny(backfilling, PostsLock.WaitForWaitersAsync(host.ConnectionString, 2));
        await using (var release = new NpgsqlCommand($"SELECT pg_advisory_unlock({gate})", holder))
            await release.ExecuteNonQueryAsync();
        await processing.WaitAsync(TimeSpan.FromSeconds(30));
        (await backfilling.WaitAsync(TimeSpan.FromSeconds(30))).ValueOrThrow().Should().Be(1);

        (await PostTagsQueueTests.RowAsync(host, flat, PostExtractionConstants.ListingUseCase)).Should().Be("0:-:free:due", "nothing looks again for a post whose row is gone");
    }

    /// <summary>Returns the operators' list the running host reads, which a test edits in place.</summary>
    private static List<PostExtractionWant> Wanted(TagsHost host) =>
        host.Scoped.GetRequiredService<IOptionsMonitor<PostExtractionOptions>>().CurrentValue.Wanted;

    /// <summary>Saves a flat and tags it as a listing.</summary>
    private static async Task<Guid> TaggedFlatAsync(TagsHost host)
    {
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        var saved = await host.SaveAsync("flat", "2-room flat", "Ijaraga 2 xonali kvartira. Narxi 500 USD oyiga.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: "listing", domains: [new { node = "real-estate", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        return saved.Post.Id;
    }

    /// <summary>Builds an answer the runner accepts and stores, and the pass's own parse refuses.</summary>
    private static string Refused()
    {
        var answer = JsonNode.Parse(PostExtractionTests.EventAnswer())!.AsObject();
        answer["relation"]!.AsObject().Remove("changes");

        return answer.ToJsonString();
    }

    /// <summary>Runs the worker once a day; a day is the longest wait a failed row has.</summary>
    private static async Task PassDaysAsync(TagsHost host, int days)
    {
        for (int day = 0; day < days; day++)
        {
            await PostExtractionTests.Extraction(host).ProcessDueAsync();
            host.Clock.Advance(TimeSpan.FromDays(1.1));
        }
    }

    private static async Task SetModeAsync(TagsHost host, ModelProcessingModeType mode) =>
        (await ContentSourceRunControls.SetAsync(host.Scoped, host.ContentSourceId, mode: mode)).ValueOrThrow();

    /// <summary>Counts the extraction calls; the tagging calls use the other system prompt.</summary>
    private static int Asked(TagsHost host) => host.Caller.Requests.Count(request => request.System == "Extract.");

    private static Task<string> AnswerAsync(TagsHost host, Guid postId) =>
        host.ScalarAsync<string>("SELECT status || ':' || error FROM scfd.post_extractions WHERE post_id=@post", ("post", postId));

    private static Task<CaptureSaveResult> SaveAsync(
        TagsHost host,
        string key,
        string text,
        params PostPrice[] prices)
    {
        string title = $"Tashkent Fashion Week {key}", keyed = $"{text} {key}";

        return host.SaveAsync(key, host.ContentSourceId, "mstar.uz", PostStoreTests.Envelope(title, keyed) with { Prices = prices },
            $"{title} {keyed} {string.Join(' ', prices.Select(price => price.Amount))}");
    }

    private static async Task<Guid> TaggedAsync(TagsHost host, string key)
    {
        host.Clock.Advance(TimeSpan.FromSeconds(1));
        var saved = await SaveAsync(host, key, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        return saved.Post.Id;
    }

    private static Task<IReadOnlyList<PostWorkClaim>> ClaimAsync(TagsHost host, string owner) => PostgresPostWorkRepository.ClaimAsync(
        host.Scoped.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey), PostExtractionConstants.UseCases, owner,
        host.Clock.GetUtcNow(), TimeSpan.FromMinutes(5), 10, CancellationToken.None);

    private static Task<string> RowAsync(TagsHost host, Guid postId) => PostTagsQueueTests.RowAsync(host, postId, Kind);
}
