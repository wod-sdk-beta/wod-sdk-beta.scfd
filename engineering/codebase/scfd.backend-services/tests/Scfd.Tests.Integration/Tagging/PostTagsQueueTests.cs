using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Testing;
using Microsoft.Extensions.Options;
using Npgsql;
using Scfd.Tests.Integration.Budget;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Subjects;
using WoD.Sdk.Beta.Be.Ai.Module;
using WoD.Sdk.Beta.Be.Ai.Prices;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;

namespace Scfd.Tests.Integration.Tagging;

/// <summary>The post-tags queue: which row a worker settles, when a failed row returns and how often it is paid.</summary>
public sealed class PostTagsQueueTests
{
    private const string Title = "Tashkent Fashion Week";
    private const string First = "Moda haftaligi 12-14 dekabr kunlari bo'ladi.";
    private const string Second = "Moda haftaligi 20-22 dekabr kunlari bo'ladi.";

    /// <summary>An answer the runner accepts and stores, and the pass's own parse refuses.</summary>
    private static readonly string Refused = TagsHost.Answer(domains: [new { node = "style-fashion" }]);

    [Fact]
    public async Task Process_ShouldLeaveNoRow_WhenTheTextWentBackBeforeTheWorkerCame()
    {
        await using var host = await TagsHost.StartAsync();
        var post = await RevertedAsync(host);

        (await host.Tags.ProcessDueAsync()).Should().Be(1, "the row still names the middle text");

        (await RowAsync(host, post)).Should().Be("none");
        host.Caller.Requests.Should().ContainSingle("the first text has its answer");
    }

    [Fact]
    public async Task Process_ShouldStopClaiming_WhenTheTextWentBackBeforeTheWorkerCame()
    {
        await using var host = await TagsHost.StartAsync();
        await RevertedAsync(host);

        int passes = 0;
        while (passes < 5 && await host.Tags.ProcessDueAsync() > 0)
            passes++;

        passes.Should().Be(1);
    }

    [Fact]
    public async Task Process_ShouldNotPayAgain_WhenTheTextWentBackAndThePromptChanged()
    {
        await using var host = await TagsHost.StartAsync();
        var post = await RevertedAsync(host);
        (await host.Scoped.GetRequiredService<IPromptsBroker>().SavePromptAsync(new PromptDraft
        {
            UseCase = PostTagsConstants.UseCase, SystemTemplate = TagsHost.SystemTemplate, UserTemplate = $"New.\n{TagsHost.UserTemplate}", By = "test",
        })).ValueOrThrow();

        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        host.Caller.Requests.Should().ContainSingle("only a re-run replaces a done answer");
        (await RowAsync(host, post)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldBackOffAndThenSettle_WhenARerunsPostWasEditedAndTheModelFails()
    {
        await using var host = await StartRerunsAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        var run = await RerunAsync(host.Scoped, saved.Post.Id);
        run.Queued.Should().Be(1);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        await host.SaveAsync("fw", Title, Second);
        host.Caller.Enqueue(ScriptedAiModelCaller.Error(AiErrorKind.RateLimited));

        for (int pass = 0; pass < 5; pass++)
            await host.Tags.ProcessDueAsync();

        host.Caller.Requests.Should().ContainSingle("a failed answer waits for its delay");
        (await RowAsync(host, saved.Post.Id)).Should().Be("1:rateLimited:free:waiting");

        host.Clock.Advance(TimeSpan.FromMinutes(16));
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        (await RowAsync(host, saved.Post.Id)).Should().Be("none", "the claim settles its own row, whatever text it was queued for");
    }

    [Fact]
    public async Task Process_ShouldBackOffWithTheErrorsNameAndLogNoText_WhenTheAnswerCannotBeStored()
    {
        var logs = new RecordedLogs();
        await using var host = await TagsHost.StartAsync(configure: services => services.AddSingleton<ILoggerProvider>(logs));
        var saved = await host.SaveAsync("fw", Title, First);
        // PostgreSQL refuses a NUL character in jsonb and quotes the text around it in its error.
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(TagsHost.Answer(flags: [new { field = "about", reason = "12-14 dekabr\0", proposed = (string?)null }]));

        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        (await RowAsync(host, saved.Post.Id)).Should().Be("1:PostgresException:free:waiting");
        host.Clock.Advance(TimeSpan.FromMinutes(14));
        (await host.Tags.ProcessDueAsync()).Should().Be(0, "the first wait is 15 minutes");
        host.Clock.Advance(TimeSpan.FromMinutes(2));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        host.Clock.Advance(TimeSpan.FromMinutes(29));
        (await host.Tags.ProcessDueAsync()).Should().Be(0, "the second wait is 30 minutes");
        (await RowAsync(host, saved.Post.Id)).Should().Be("2:PostgresException:free:waiting");
        host.Caller.Requests.Should().ContainSingle("the stored answer is reused");
        logs.Text.Should().Contain("Post tagging failed for post").And.NotContain("12-14 dekabr");
    }

    [Fact]
    public async Task Process_ShouldLogWithinTheClaimsIds_WhenATaggingFails()
    {
        var logs = new FakeLogCollector();
        await using var host = await TagsHost.StartAsync(configure: services => services.AddSingleton<ILoggerProvider>(new FakeLoggerProvider(logs)));
        var saved = await host.SaveAsync("fw", Title, First);
        // The NUL character makes the store refuse the answer, which fails the claim.
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(TagsHost.Answer(flags: [new { field = "about", reason = "a\0", proposed = (string?)null }]));

        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        var failed = logs.GetSnapshot().Should().ContainSingle(record => record.Id.Id == 1406).Which;
        failed.Scopes.OfType<IReadOnlyDictionary<string, object?>>().Should().ContainSingle()
            .Which.Should().Contain("PostId", saved.Post.Id).And.ContainKeys("ReprocessingRunId", "LeaseOwner");
    }

    [Fact]
    public async Task Process_ShouldAskTheModelAnewOncePerWait_WhenTheLastAnswerWasInvalid()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused);

        for (int attempt = 1; attempt <= 2; attempt++)
        {
            (await host.Tags.ProcessDueAsync()).Should().Be(1);
            (await host.Tags.ProcessDueAsync()).Should().Be(0);
            host.Caller.Requests.Should().HaveCount(attempt, "one wait costs one call");
            (await RowAsync(host, saved.Post.Id)).Should().Be($"{attempt}:answerInvalid:free:waiting");
            host.Clock.Advance(TimeSpan.FromDays(1.1));
        }

        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(TagsHost.Answer());
        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        host.Caller.Requests.Should().HaveCount(3, "the third answer may still be the good one");
        (await host.ScalarAsync<string>("SELECT status FROM scfd.post_tags WHERE post_id=@post", ("post", saved.Post.Id))).Should().Be("done");
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");
    }

    [Theory]
    [InlineData("answerInvalid")]
    [InlineData("schemaInvalid")]
    [InlineData("refused")]
    [InlineData("providerFailed")]
    public async Task Process_ShouldAskThreeTimesInAll_WhenTheAnswerStaysInvalid(string reason)
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => reason switch
        {
            "answerInvalid" => ScriptedAiModelCaller.Answer(Refused),
            "schemaInvalid" => ScriptedAiModelCaller.Answer("""{"subjectType":"event"}"""),
            "refused" => ScriptedAiModelCaller.Refusal(),
            // The model spent its whole output budget and answered with no text.
            _ => ScriptedAiModelCaller.Error(AiErrorKind.InvalidResponse) with { OutputTokens = 1024 },
        };

        await PassDaysAsync(host, 60);

        host.Caller.Requests.Should().HaveCount(3);
        (await AnswerAsync(host, saved.Post.Id)).Should().Be($"failed:{reason}");
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");

        // A save that changes other fields and a backfill queue the failed text again.
        var priced = PostStoreTests.Envelope(Title, First) with { Prices = [new() { Amount = 5m, Currency = "USD", RoleType = PriceRoleType.Listed }] };
        (await host.SaveAsync("fw", host.ContentSourceId, "mstar.uz", priced, page: "priced")).Post.Revision.Should().BeGreaterThan(saved.Post.Revision);
        (await RowAsync(host, saved.Post.Id)).Should().Be("0:-:free:due");
        await PassDaysAsync(host, 1);
        (await host.Tags.BackfillAsync(new PostTagsBackfillRequest())).ValueOrThrow().Should().Be(1);
        await PassDaysAsync(host, 1);

        host.Caller.Requests.Should().HaveCount(3, "the text had its three answers, whatever the revision");
        (await AnswerAsync(host, saved.Post.Id)).Should().Be($"failed:{reason}");
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldNotCountAnOutage_WhenTheAnswerStaysInvalid()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(Refused), ScriptedAiModelCaller.Error(AiErrorKind.Unavailable),
            ScriptedAiModelCaller.Error(AiErrorKind.Timeout));
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused);

        await PassDaysAsync(host, 60);

        host.Caller.Requests.Should().HaveCount(5, "three answers and two outages");
        (await AnswerAsync(host, saved.Post.Id)).Should().Be("failed:answerInvalid");
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldKeepAskingAndHalfTheAttempts_WhenOnlyTheProviderIsDown()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Error(AiErrorKind.Unavailable);

        await PassDaysAsync(host, 20);

        host.Caller.Requests.Should().HaveCount(20, "an outage that charges nothing never parks the row");
        (await RowAsync(host, saved.Post.Id)).Should().Be("6:providerUnavailable:free:due");

        host.Caller.Respond = _ => ScriptedAiModelCaller.Error(AiErrorKind.Timeout);
        await PassDaysAsync(host, 20);

        host.Caller.Requests.Should().HaveCount(26, "the outage left the row half of its attempts");
        (await RowAsync(host, saved.Post.Id)).Should().Be("12:timeout:free:waiting");
    }

    [Fact]
    public async Task Process_ShouldParkARowThatKeepsFailing_UntilItsTextChanges()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Error(AiErrorKind.Timeout);

        await PassDaysAsync(host, 20);

        host.Caller.Requests.Should().HaveCount(12, "the twelfth failure parks the row");
        (await RowAsync(host, saved.Post.Id)).Should().Be("12:timeout:free:waiting");

        await host.SaveAsync("fw", Title, Second);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(TagsHost.Answer());
        await PassDaysAsync(host, 1);

        (await RowAsync(host, saved.Post.Id)).Should().Be("none", "the new text is asked for again");
        host.Caller.Requests.Should().HaveCount(13);
    }

    [Fact]
    public async Task Process_ShouldAskAgain_WhenTheTextChangedAfterItsLastInvalidAnswer()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused);
        await PassDaysAsync(host, 10);
        host.Caller.Requests.Should().HaveCount(3);

        await host.SaveAsync("fw", Title, Second);
        await PassDaysAsync(host, 10);

        host.Caller.Requests.Should().HaveCount(6, "the new text has its own three");
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");

        await host.SaveAsync("fw", $"{Title} 2026", Second);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(TagsHost.Answer());
        await PassDaysAsync(host, 1);

        (await host.ScalarAsync<string>("SELECT string_agg(status,',' ORDER BY created_at) FROM scfd.post_tags")).Should().Be("failed,failed,done");
    }

    [Fact]
    public async Task Process_ShouldAskAgain_WhenThePromptChangedOrAnOperatorRerunsThePost()
    {
        await using var host = await StartRerunsAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused);
        await PassDaysAsync(host, 10);
        host.Caller.Requests.Should().HaveCount(3);

        var run = await RerunAsync(host.Scoped, saved.Post.Id);
        await PassDaysAsync(host, 10);

        host.Caller.Requests.Should().HaveCount(6, "a re-run has its own three");
        (await host.Scoped.GetRequiredService<IPostReprocessingBroker>().GetRunAsync(run.RunId!.Value)).ValueOrThrow().IsDone.Should().BeTrue();

        (await host.Scoped.GetRequiredService<IPromptsBroker>().SavePromptAsync(new PromptDraft
        {
            UseCase = PostTagsConstants.UseCase, SystemTemplate = TagsHost.SystemTemplate, UserTemplate = $"New.\n{TagsHost.UserTemplate}", By = "test",
        })).ValueOrThrow();
        (await host.Tags.BackfillAsync(new PostTagsBackfillRequest())).ValueOrThrow().Should().Be(1);
        await PassDaysAsync(host, 10);

        host.Caller.Requests.Should().HaveCount(9, "a new prompt version has its own three");
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldGiveUpAtTheConfiguredNumber()
    {
        await using var host = await TagsHost.StartAsync(configure: services => services.Configure<PostTagsOptions>(options => options.MaxInvalidAnswers = 1));
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused);

        await PassDaysAsync(host, 5);

        host.Caller.Requests.Should().ContainSingle();
        (await AnswerAsync(host, saved.Post.Id)).Should().Be("failed:answerInvalid");
    }

    [Fact]
    public async Task Process_ShouldKeepAskingTheOtherRoutes_WhenTheFirstOneUsedUpTheInvalidAnswers()
    {
        await using var host = await StartRoutesAsync(3, new PostTagsOptions().LeaseDuration);
        host.Scoped.GetRequiredService<IOptions<PostTagsOptions>>().Value.MaxInvalidAnswers = 3;
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = request => request.Model.Model == "m1" ? ScriptedAiModelCaller.Answer("{}")
            : ScriptedAiModelCaller.Error(AiErrorKind.Unavailable);

        await PassDaysAsync(host, 5);

        host.Caller.Requests.CountBy(request => request.Model.Model).Should().BeEquivalentTo(
            new Dictionary<string, int> { ["m1"] = 3, ["m2"] = 5, ["m3"] = 5 }, "an outage is no answer, so those two stay open");

        host.Caller.Respond = request => ScriptedAiModelCaller.Answer(request.Model.Model == "m3" ? TagsHost.Answer() : "{}");
        await PassDaysAsync(host, 2);

        (await host.ScalarAsync<string>("SELECT status || ':' || model FROM scfd.post_tags WHERE post_id=@post", ("post", saved.Post.Id)))
            .Should().Be("done:anthropic/m3");
        host.Caller.Requests.Should().HaveCount(15, "one more answer from each of the two");
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldWaitUnpaid_WhenTheGuardLeavesOnlyARouteTheTextMayNotAsk()
    {
        await using var host = await TagsHost.StartAsync(configure: services =>
        {
            services.Configure<PostTagsOptions>(options => (options.Models, options.MaxInvalidAnswers) = (["anthropic/m1", "anthropic/m2"], 3));
            services.Configure<ProcessingBudgetOptions>(options => (options.LimitUsd, options.SoftShare) = (0.1m, 0.5m));
        });
        await PriceAsync(host, 2);
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = request => request.Model.Model == "m1" ? ScriptedAiModelCaller.Error(AiErrorKind.Unavailable)
            : ScriptedAiModelCaller.Answer("{}", inputTokens: 20_000, outputTokens: 0);
        await PassDaysAsync(host, 3);
        host.Caller.Requests.CountBy(request => request.Model.Model).Should().BeEquivalentTo(new Dictionary<string, int> { ["m1"] = 3, ["m2"] = 3 });

        await PassDaysAsync(host, 2);

        host.Caller.Requests.Should().HaveCount(6, "past half the limit only the last route is asked, and this text used up its answers");
        (await RowAsync(host, saved.Post.Id)).Should().Be("5:budgetExhausted:free:due");

        host.Clock.SetUtcNow(new DateTimeOffset(2026, 12, 1, 0, 5, 0, TimeSpan.Zero));
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(TagsHost.Answer());
        await PassDaysAsync(host, 1);

        (await host.ScalarAsync<string>("SELECT status || ':' || model FROM scfd.post_tags WHERE post_id=@post", ("post", saved.Post.Id)))
            .Should().Be("done:anthropic/m1", "the next window has spent nothing");
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldPayOneAnswerPerRouteBeyondTheLimit_WhenEveryRouteAnswersBadly()
    {
        await using var host = await StartRoutesAsync(3, new PostTagsOptions().LeaseDuration);
        host.Scoped.GetRequiredService<IOptions<PostTagsOptions>>().Value.MaxInvalidAnswers = 3;
        var saved = await host.SaveAsync("fw", Title, First);
        bool isBack = false;
        int paid = 0;
        host.Caller.Respond = request =>
        {
            if (request.Model.Model != "m1" && !isBack)
                return ScriptedAiModelCaller.Error(AiErrorKind.Unavailable);

            paid++;
            return ScriptedAiModelCaller.Answer(Refused);
        };
        await PassDaysAsync(host, 4);
        isBack = true;

        await PassDaysAsync(host, 10);

        paid.Should().Be(3 + 3 - 1, "the first route used up the limit, and each other route answered once");
        (await AnswerAsync(host, saved.Post.Id)).Should().Be("failed:answerInvalid");
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldLeaveAnotherWorkersClaim_WhenItsOwnLeaseRanOut()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ =>
        {
            host.Clock.Advance(new PostTagsOptions().LeaseDuration + TimeSpan.FromSeconds(1));
            ClaimAsync(host, "second").GetAwaiter().GetResult().Should().ContainSingle();
            return ScriptedAiModelCaller.Error(AiErrorKind.Timeout);
        };

        await host.Tags.ProcessDueAsync();

        (await RowAsync(host, saved.Post.Id)).Should().Be("2:-:second:due", "the late failure neither releases nor delays the second worker's row");
    }

    [Fact]
    public async Task Process_ShouldPayEachPostOnce_WhenABatchOutlivesItsLease()
    {
        await using var host = await TagsHost.StartAsync(configure: services =>
            services.Configure<PostTagsOptions>(options => options.LeaseDuration = TimeSpan.FromMinutes(2)));
        for (int index = 0; index < 6; index++)
            await host.SaveAsync($"fw{index}", $"{Title} {index}", $"{First} {index}");
        await using var other = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        int byFirst = 0, bySecond = 0;
        bool isSecond = false;
        // Every call takes 50 seconds and fails; the second worker comes during the third, 30 seconds after the batch's lease ended.
        host.Caller.Respond = _ =>
        {
            if (isSecond)
            {
                bySecond++;
                return ScriptedAiModelCaller.Error(AiErrorKind.Timeout);
            }

            host.Clock.Advance(TimeSpan.FromSeconds(50));
            if (++byFirst == 3)
            {
                isSecond = true;
                other.ServiceProvider.GetRequiredService<IPostTagsBroker>().ProcessDueAsync().GetAwaiter().GetResult();
                isSecond = false;
            }

            return ScriptedAiModelCaller.Error(AiErrorKind.Timeout);
        };

        await host.Tags.ProcessDueAsync();

        (byFirst, bySecond).Should().Be((3, 3), "the row being paid for keeps its renewed lease, and the first worker skips the rows it lost");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE lease_owner IS NULL AND attempts BETWEEN 1 AND 2")).Should().Be(6);
    }

    [Fact]
    public async Task Process_ShouldNotPayAgainForAText_WhenThePostGoesBackAndForthBetweenTwo()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused);
        await PassDaysAsync(host, 1);

        // Each text is asked about once per turn, so no turn alone reaches the cap.
        for (int turn = 0; turn < 5; turn++)
            foreach (var text in new[] { Second, First })
            {
                await host.SaveAsync("fw", Title, text);
                await PassDaysAsync(host, 1);
            }

        host.Caller.Requests.Should().HaveCount(6, "each of the two texts has its own three");
        host.Caller.Requests.Count(request => request.User.Contains(First, StringComparison.Ordinal)).Should().Be(3);
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");
    }

    [Fact]
    public async Task Process_ShouldNotPayAgainForAText_WhenARerunsPostGoesBackAndForthBetweenTwo()
    {
        await using var host = await StartRerunsAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused);
        (await RerunAsync(host.Scoped, saved.Post.Id)).Queued.Should().Be(1);
        await PassDaysAsync(host, 1);

        for (int turn = 0; turn < 5; turn++)
            foreach (var text in new[] { Second, First })
            {
                await host.SaveAsync("fw", Title, text);
                await PassDaysAsync(host, 1);
            }

        host.Caller.Requests.Should().HaveCount(6, "a new text moves the row's queue time, not the re-run's start");
    }

    [Fact]
    public async Task Process_ShouldGiveAnotherModelItsOwnAttempts_UnderTheSamePromptVersion()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused);
        await PassDaysAsync(host, 10);
        host.Caller.Requests.Should().HaveCount(3);

        var settings = host.Scoped.GetRequiredService<IOptions<PostTagsOptions>>().Value;
        settings.Models = ["OpenAI/gpt-6-mini"];
        (await host.Tags.BackfillAsync(new PostTagsBackfillRequest())).ValueOrThrow().Should().Be(1);
        await PassDaysAsync(host, 10);

        host.Caller.Requests.Skip(3).Select(request => request.Model.ToString()).Should()
            .Equal(Enumerable.Repeat("openai/gpt-6-mini", 3), "the first model's answers say nothing about the second's");
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");

        settings.Models = [PostTagsConstants.DefaultModel];
        (await host.Tags.BackfillAsync(new PostTagsBackfillRequest())).ValueOrThrow().Should().Be(1);
        await PassDaysAsync(host, 10);

        host.Caller.Requests.Should().HaveCount(6, "the first model keeps the answers it had");
    }

    [Fact]
    public async Task Process_ShouldLeaveEvalRunsOutOfTheCap()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused);
        await LogThreeAnswersAsync(host, saved.Post, evalRunId: Guid.CreateVersion7());

        await PassDaysAsync(host, 10);

        host.Caller.Requests.Should().HaveCount(6, "three eval answers and the text's own three");
    }

    [Fact]
    public async Task Process_ShouldAskNothing_WhenWorkersDiedBeforeTheyStoredTheLastInvalidAnswer()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(Refused);
        await LogThreeAnswersAsync(host, saved.Post, evalRunId: null);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_tags")).Should().Be(0);

        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        host.Caller.Requests.Should().HaveCount(3, "the log holds the answers that no worker stored");
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Run_ShouldPayEachRouteOnce_AndReportWhatTheyCost(int routes)
    {
        await using var host = await StartRoutesAsync(routes, new PostTagsOptions().LeaseDuration);
        var saved = await host.SaveAsync("fw", Title, First);
        await PriceAsync(host, routes);
        // The last route's answer passes the schema and is logged; every route before it misses the schema.
        host.Caller.Respond = request => ScriptedAiModelCaller.Answer(request.Model.Model == $"m{routes}" ? Refused : "{}", inputTokens: 1000, outputTokens: 0);

        for (int wait = 1; wait <= 2; wait++)
        {
            var run = (await host.Tags.RunAsync(saved.Post.Id)).ValueOrThrow();

            host.Caller.Requests.Should().HaveCount(wait * routes, "a logged answer is asked for anew on its own route only");
            host.Caller.Requests.TakeLast(routes).Select(request => request.Model.Model).Should().OnlyHaveUniqueItems();
            run.CostMicroUsd.Should().Be(routes * 1000, "a wait's cost is that of every route it asked");
            run.IsFromCache.Should().BeFalse();
        }

        (await host.ScalarAsync<long>("SELECT sum(cost_micro_usd)::bigint FROM ai.ai_inferences")).Should().Be(2 * routes * 1000);
    }

    [Fact]
    public async Task Run_ShouldReportTheRouteItPaid_WhenTheNextOneAnswersFromTheLog()
    {
        await using var host = await StartRoutesAsync(2, new PostTagsOptions().LeaseDuration);
        var saved = await host.SaveAsync("fw", Title, First);
        await PriceAsync(host, 2);
        host.Caller.Respond = request => ScriptedAiModelCaller.Answer(request.Model.Model == "m2" ? TagsHost.Answer() : "{}", inputTokens: 1000, outputTokens: 0);
        (await host.Tags.RunAsync(saved.Post.Id)).ValueOrThrow().CostMicroUsd.Should().Be(2000);

        var again = (await host.Tags.RunAsync(saved.Post.Id)).ValueOrThrow();

        again.IsFromCache.Should().BeTrue();
        again.CostMicroUsd.Should().Be(1000, "the first route was asked again and paid");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task Process_ShouldHoldItsRowThroughTheLongestWait(int routes)
    {
        // The lease outlasts one route's call and no more.
        await using var host = await StartRoutesAsync(routes, LongestRoute + TimeSpan.FromSeconds(1));
        var saved = await host.SaveAsync("fw", Title, First);
        // The last route has a refused answer in the log, so the second wait asks it anew.
        host.Caller.Respond = request => ScriptedAiModelCaller.Answer(request.Model.Model == $"m{routes}" ? Refused : "{}");
        await host.Tags.ProcessDueAsync();
        host.Clock.Advance(TimeSpan.FromDays(1.1));
        int taken = 0;
        host.Caller.Respond = _ =>
        {
            host.Clock.Advance(LongestRoute);
            taken += ClaimAsync(host, "second").GetAwaiter().GetResult().Count;
            return ScriptedAiModelCaller.Error(AiErrorKind.Timeout);
        };

        await host.Tags.ProcessDueAsync();

        taken.Should().Be(0, "the lease is renewed before each route");
        host.Caller.Requests.Should().HaveCount(2 * routes);
        (await RowAsync(host, saved.Post.Id)).Should().Be("2:timeout:free:waiting");
    }

    [Fact]
    public async Task Process_ShouldAskNoFurtherRoute_WhenItLostTheRow()
    {
        await using var host = await StartRoutesAsync(3, TimeSpan.FromMinutes(1));
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ =>
        {
            host.Clock.Advance(TimeSpan.FromMinutes(2));
            ClaimAsync(host, "second").GetAwaiter().GetResult().Should().ContainSingle();
            return ScriptedAiModelCaller.Error(AiErrorKind.Timeout);
        };

        await host.Tags.ProcessDueAsync();

        host.Caller.Requests.Should().ContainSingle("the second worker asks from here on");
        (await RowAsync(host, saved.Post.Id)).Should().Be("2:-:second:due");
    }

    [Fact]
    public async Task Process_ShouldAskNothing_WhenItLostTheRowWhileItWaitedForTheLimit()
    {
        var budget = new WaitingBudget();
        await using var host = await TagsHost.StartAsync(configure: services => services.AddSingleton<IProcessingBudget>(budget));
        var saved = await host.SaveAsync("fw", Title, First);
        budget.Wait = async () =>
        {
            host.Clock.Advance(new PostTagsOptions().LeaseDuration + TimeSpan.FromSeconds(1));
            (await ClaimAsync(host, "second")).Should().ContainSingle();
        };

        await host.Tags.ProcessDueAsync();

        host.Caller.Requests.Should().BeEmpty("the second worker asks from here on");
        (await RowAsync(host, saved.Post.Id)).Should().Be("2:-:second:due");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_tags")).Should().Be(0, "nothing was asked, so there is no answer to store");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void LeaseDuration_ShouldOutlastEveryRoutesRetries(int routes)
    {
        new PostTagsOptions().LeaseDuration.Should().BeGreaterThan(routes * LongestRoute);
        new PostExtractionOptions().LeaseDuration.Should().BeGreaterThan(routes * LongestRoute);
    }

    [Fact]
    public async Task Claim_ShouldReadEachKindInTheOrderOfItsIndex()
    {
        await using var host = await TagsHost.StartAsync();

        string plan = await QueryPlan.ReadAsync(host.ConnectionString, PostgresPostWorkRepository.ClaimSql, ("owner", "worker"),
            ("until", host.Clock.GetUtcNow()), ("kinds", PostExtractionConstants.UseCases.ToArray()), ("now", host.Clock.GetUtcNow()), ("batch", 10));

        plan.Should().Contain("Index Scan using ix_post_work_due").And.NotContain("Sort Key: post_work.", "a backfill queues a whole table at one instant");
    }

    [Fact]
    public async Task Claim_ShouldTakeTheOldestRowsOfAllItsKinds()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        await host.ExecuteAsync("DELETE FROM scfd.post_work");
        string[] kinds = [PostTagsConstants.WorkKind, .. PostExtractionConstants.UseCases];
        for (int index = 0; index < kinds.Length; index++)
            await host.ExecuteAsync("""
                INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before) VALUES(@post,@kind,sha256('x'),@at,@at)
                """, ("post", saved.Post.Id), ("kind", kinds[index]), ("at", host.Clock.GetUtcNow().AddMinutes(-index)));

        var claims = await PostgresPostWorkRepository.ClaimAsync(Data(host), kinds, "first", host.Clock.GetUtcNow(), TimeSpan.FromMinutes(5), 2,
            CancellationToken.None);

        claims.Select(claim => claim.Kind).Should().BeEquivalentTo([kinds[^1], kinds[^2]], "the limit holds over the kinds, the oldest first");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE lease_owner IS NULL")).Should().Be(1);
    }

    [Fact]
    public async Task Process_ShouldKeepARerunsRow_WhenItWasQueuedOverAnExpiredLease()
    {
        await using var host = await StartRerunsAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        await using var other = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        PostRerunModel? run = null;
        host.Caller.Respond = _ =>
        {
            host.Clock.Advance(new PostTagsOptions().LeaseDuration + TimeSpan.FromSeconds(1));
            run = RerunAsync(other.ServiceProvider, saved.Post.Id).GetAwaiter().GetResult();
            return ScriptedAiModelCaller.Answer(TagsHost.Answer());
        };

        await host.Tags.ProcessDueAsync();

        var reruns = host.Scoped.GetRequiredService<IPostReprocessingBroker>();
        (await reruns.GetRunAsync(run!.RunId!.Value)).ValueOrThrow().IsDone.Should().BeFalse("the re-run's row was not processed yet");
        (await RowAsync(host, saved.Post.Id)).Should().Be("0:-:free:due", "the late worker frees the row for the next pass");

        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        (await reruns.GetRunAsync(run.RunId!.Value)).ValueOrThrow().IsDone.Should().BeTrue();
        host.Caller.Requests.Should().ContainSingle("the re-run reads the stored answer");
    }

    [Fact]
    public async Task Renew_ShouldRefuseAndFreeARowQueuedAgain()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        var claim = (await ClaimAsync(host, "first")).Should().ContainSingle().Which;
        var until = host.Clock.GetUtcNow() + TimeSpan.FromHours(1);

        (await PostgresPostWorkRepository.RenewAsync(Data(host), claim, until, CancellationToken.None)).Should().BeTrue();
        (await host.ScalarAsync<bool>("SELECT lease_until=@until FROM scfd.post_work", ("until", until))).Should().BeTrue();

        await host.SaveAsync("fw", Title, Second);

        (await PostgresPostWorkRepository.RenewAsync(Data(host), claim, until, CancellationToken.None)).Should().BeFalse();
        (await RowAsync(host, saved.Post.Id)).Should().Be("0:-:free:due", "the newer text waits for no lease");
    }

    [Fact]
    public async Task Run_ShouldLeaveARowAWorkerHolds_AndSettleAWaitingOne()
    {
        await using var host = await TagsHost.StartAsync();
        var held = await host.SaveAsync("held", Title, First);
        var claim = (await ClaimAsync(host, "worker")).Should().ContainSingle().Which;
        var waiting = await host.SaveAsync("waiting", "Book fair", Second);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Error(AiErrorKind.Timeout);

        (await host.Tags.RunAsync(held.Post.Id)).ValueOrThrow().Status.Should().Be(ExtractionStatus.Failed);
        (await host.Tags.RunAsync(waiting.Post.Id)).ValueOrThrow().Status.Should().Be(ExtractionStatus.Failed);

        (await RowAsync(host, held.Post.Id)).Should().Be("1:-:worker:due");
        (await RowAsync(host, waiting.Post.Id)).Should().Be("0:timeout:free:waiting");

        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(TagsHost.Answer());
        (await host.Tags.RunAsync(held.Post.Id)).ValueOrThrow().IsStored.Should().BeTrue();
        (await host.Tags.RunAsync(waiting.Post.Id)).ValueOrThrow().IsStored.Should().BeTrue();

        (await RowAsync(host, held.Post.Id)).Should().Be("1:-:worker:due", "the worker settles its own row");
        (await RowAsync(host, waiting.Post.Id)).Should().Be("none");

        await PostgresPostWorkRepository.SettleAsync(Data(host), claim, null, null, CancellationToken.None);

        (await RowAsync(host, held.Post.Id)).Should().Be("none");
    }

    [Fact]
    public async Task Run_ShouldLeaveARowGivenUp_WhenTheDirectCallFailsToo()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Error(AiErrorKind.Timeout);
        await PassDaysAsync(host, 20);
        host.Caller.Requests.Should().HaveCount(12, "the twelfth failure parks the row");

        (await host.Tags.RunAsync(saved.Post.Id)).ValueOrThrow().Status.Should().Be(ExtractionStatus.Failed);
        await PassDaysAsync(host, 3);

        host.Caller.Requests.Should().HaveCount(13, "only the operator's own call was paid");
        (await RowAsync(host, saved.Post.Id)).Should().Be("12:timeout:free:waiting");
    }

    /// <summary>The longest one route's call lasts at the AI module's defaults: every try times out.</summary>
    internal static TimeSpan LongestRoute { get; } = Longest(new AiModuleOptions(), new AiProviderOptions());

    private static TimeSpan Longest(AiModuleOptions module, AiProviderOptions provider)
    {
        return (module.RetriesPerModel + 1) * TimeSpan.FromSeconds(provider.TimeoutSeconds)
            + Enumerable.Range(0, module.RetriesPerModel).Aggregate(TimeSpan.Zero, (sum, retry) => sum + module.RetryDelay * (1 << retry));
    }

    /// <summary>Starts a host whose routes are <c>anthropic/m1</c> and on, with a cap that no two waits reach.</summary>
    private static Task<TagsHost> StartRoutesAsync(int routes, TimeSpan lease)
    {
        return TagsHost.StartAsync(configure: services =>
            services.Configure<PostTagsOptions>(options =>
            {
                options.Models = [.. Enumerable.Range(1, routes).Select(route => $"anthropic/m{route}")];
                options.LeaseDuration = lease;
                options.MaxInvalidAnswers = 10;
            }));
    }

    /// <summary>Prices each route at one micro-USD per input token.</summary>
    internal static async Task PriceAsync(TagsHost host, int routes)
    {
        for (int route = 1; route <= routes; route++)
            (await host.Scoped.GetRequiredService<IModelPricesBroker>().PutAsync(new ModelPriceModel
            {
                Provider = "anthropic", Model = $"m{route}", EffectiveFromUtc = host.Clock.GetUtcNow(), InputPerMTokMicroUsd = 1_000_000,
                OutputPerMTokMicroUsd = 0,
            })).ValueOrThrow();
    }

    /// <summary>Logs three answers to the post's text as a call of the pass does, and stores none of them.</summary>
    private static async Task LogThreeAnswersAsync(
        TagsHost host,
        PostModel post,
        Guid? evalRunId)
    {
        for (int answer = 0; answer < 3; answer++)
            (await host.Scoped.GetRequiredService<IAiRunner>().RunAsync(new AiRunRequest
            {
                UseCase = PostTagsConstants.UseCase, Subject = $"{PostTagsConstants.SubjectPrefix}{post.Id:D}@{post.Revision}", Fresh = true,
                Models = [PostTagsConstants.DefaultModel], EvalRunId = evalRunId, Variables = PostTagsContent.Variables(post.Base, null, "none", 4000),
            })).ValueOrThrow();
    }

    /// <summary>Runs the worker once a day; a day is the longest wait a failed row has.</summary>
    private static async Task PassDaysAsync(TagsHost host, int days)
    {
        for (int day = 0; day < days; day++)
        {
            await host.Tags.ProcessDueAsync();
            host.Clock.Advance(TimeSpan.FromDays(1.1));
        }
    }

    private static Task<string> AnswerAsync(TagsHost host, Guid postId)
    {
        return host.ScalarAsync<string>("SELECT status || ':' || error FROM scfd.post_tags WHERE post_id=@post", ("post", postId));
    }

    /// <summary>Tags a post, changes its text and changes it back, so the queued row names a text the post lost.</summary>
    private static async Task<Guid> RevertedAsync(TagsHost host)
    {
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(TagsHost.Answer());
        await host.Tags.ProcessDueAsync();
        foreach (var text in new[] { Second, First })
        {
            host.Clock.Advance(TimeSpan.FromHours(1));
            await host.SaveAsync("fw", Title, text);
        }

        return saved.Post.Id;
    }

    private static Task<TagsHost> StartRerunsAsync()
    {
        return TagsHost.StartAsync(configure: services =>
        {
            services.AddScfdPostExtraction();
            services.AddScfdPostReprocessing();
        });
    }

    private static async Task<PostRerunModel> RerunAsync(IServiceProvider services, Guid postId)
    {
        return (await services.GetRequiredService<IPostReprocessingBroker>().RerunAsync(new PostRerunRequest
        {
            PostIds = [postId], UseCases = [PostTagsConstants.UseCase],
        })).ValueOrThrow();
    }

    private static NpgsqlDataSource Data(TagsHost host)
    {
        return host.Scoped.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);
    }

    private static Task<IReadOnlyList<PostWorkClaim>> ClaimAsync(TagsHost host, string owner)
    {
        return PostgresPostWorkRepository.ClaimAsync(Data(host),
            [PostTagsConstants.WorkKind], owner, host.Clock.GetUtcNow(), TimeSpan.FromMinutes(5), 10, CancellationToken.None);
    }

    private static Task<string> RowAsync(TagsHost host, Guid postId)
    {
        return RowAsync(host, postId, PostTagsConstants.WorkKind);
    }

    /// <summary>Reads a row as <c>attempts:error:owner:due or waiting</c>, or <c>none</c>.</summary>
    internal static Task<string> RowAsync(
        TagsHost host,
        Guid postId,
        string kind)
    {
        return host.ScalarAsync<string>("""
            SELECT COALESCE((SELECT attempts || ':' || COALESCE(last_error,'-') || ':' || COALESCE(lease_owner,'free') || ':'
                || CASE WHEN not_before<=@now THEN 'due' ELSE 'waiting' END FROM scfd.post_work WHERE post_id=@post AND kind=@kind),'none')
            """, ("post", postId), ("kind", kind), ("now", host.Clock.GetUtcNow()));
    }
}
