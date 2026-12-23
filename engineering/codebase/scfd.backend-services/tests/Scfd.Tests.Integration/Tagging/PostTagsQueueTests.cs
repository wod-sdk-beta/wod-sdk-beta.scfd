using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Ai.Module;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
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
        PostHost.Value(await ContentSourceRunControls.SetAsync(host.Scoped, host.ContentSourceId, mode: ModelProcessingModeType.Manual));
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
    public async Task Process_ShouldAskThreeTimesInAll_WhenTheAnswerStaysInvalid(string reason)
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => reason == "refused" ? ScriptedAiModelCaller.Refusal()
            : ScriptedAiModelCaller.Answer(reason == "answerInvalid" ? Refused : """{"subjectType":"event"}""");

        await PassDaysAsync(host, 60);

        host.Caller.Requests.Should().HaveCount(3);
        (await AnswerAsync(host, saved.Post.Id)).Should().Be($"failed:{reason}");
        (await RowAsync(host, saved.Post.Id)).Should().Be("none");

        // A save that changes other fields and a backfill queue the failed text again.
        var priced = PostStoreTests.Envelope(Title, First) with { Prices = [new() { Amount = 5m, Currency = "USD", RoleType = PriceRoleType.Listed }] };
        (await host.SaveAsync("fw", Title, First, envelope: priced, page: "priced")).Post.Revision.Should().BeGreaterThan(saved.Post.Revision);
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
    public async Task Process_ShouldKeepAsking_WhenOnlyTheProviderIsDown()
    {
        await using var host = await TagsHost.StartAsync();
        var saved = await host.SaveAsync("fw", Title, First);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Error(AiErrorKind.Unavailable);

        await PassDaysAsync(host, 10);

        host.Caller.Requests.Should().HaveCount(10);
        (await RowAsync(host, saved.Post.Id)).Should().Be("10:providerUnavailable:free:due");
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
    public void LeaseDuration_ShouldOutlastACallThatRetriesOnTwoRoutes()
    {
        var module = new AiModuleOptions();
        var call = 2 * ((module.RetriesPerModel + 1) * TimeSpan.FromSeconds(new AiProviderOptions().TimeoutSeconds)
            + Enumerable.Range(0, module.RetriesPerModel).Aggregate(TimeSpan.Zero, (sum, retry) => sum + module.RetryDelay * (1 << retry)));

        new PostTagsOptions().LeaseDuration.Should().BeGreaterThan(call);
        new PostExtractionOptions().LeaseDuration.Should().BeGreaterThan(call);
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

    /// <summary>Runs the worker once a day; a day is the longest wait a failed row has.</summary>
    private static async Task PassDaysAsync(TagsHost host, int days)
    {
        for (int day = 0; day < days; day++)
        {
            await host.Tags.ProcessDueAsync();
            host.Clock.Advance(TimeSpan.FromDays(1.1));
        }
    }

    private static Task<string> AnswerAsync(TagsHost host, Guid postId) =>
        host.ScalarAsync<string>("SELECT status || ':' || error FROM scfd.post_tags WHERE post_id=@post", ("post", postId));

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

    private static Task<TagsHost> StartRerunsAsync() => TagsHost.StartAsync(configure: services =>
    {
        services.AddScfdPostExtraction();
        services.AddScfdPostReprocessing();
    });

    private static async Task<PostRerunModel> RerunAsync(IServiceProvider services, Guid postId) =>
        (await services.GetRequiredService<IPostReprocessingBroker>().RerunAsync(new PostRerunRequest
        {
            PostIds = [postId], UseCases = [PostTagsConstants.UseCase],
        })).ValueOrThrow();

    private static NpgsqlDataSource Data(TagsHost host) => host.Scoped.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey);

    private static Task<IReadOnlyList<PostWorkClaim>> ClaimAsync(TagsHost host, string owner) => PostgresPostWorkRepository.ClaimAsync(Data(host),
        [PostTagsConstants.WorkKind], owner, host.Clock.GetUtcNow(), TimeSpan.FromMinutes(5), 10, CancellationToken.None);

    /// <summary>Reads a row as <c>attempts:error:owner:due or waiting</c>, or <c>none</c>.</summary>
    internal static Task<string> RowAsync(TagsHost host, Guid postId, string kind = PostTagsConstants.WorkKind) => host.ScalarAsync<string>("""
        SELECT COALESCE((SELECT attempts || ':' || COALESCE(last_error,'-') || ':' || COALESCE(lease_owner,'free') || ':'
            || CASE WHEN not_before<=@now THEN 'due' ELSE 'waiting' END FROM scfd.post_work WHERE post_id=@post AND kind=@kind),'none')
        """, ("post", postId), ("kind", kind), ("now", host.Clock.GetUtcNow()));
}
