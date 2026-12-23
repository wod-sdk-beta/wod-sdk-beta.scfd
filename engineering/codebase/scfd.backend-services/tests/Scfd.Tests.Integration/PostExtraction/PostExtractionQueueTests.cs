using System.Text.Json.Nodes;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.Tagging;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;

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
    public async Task Process_ShouldAskThreeTimesInAll_WhenTheAnswerStaysInvalid(string reason)
    {
        await using var host = await PostExtractionTests.StartAsync(PostExtractionTests.Want("event", "style-fashion"));
        var post = await TaggedAsync(host, "fw");
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(reason == "answerInvalid" ? Refused() : "{}");

        await PassDaysAsync(host, 60);

        Asked(host).Should().Be(3);
        (await AnswerAsync(host, post)).Should().Be($"failed:{reason}");
        (await RowAsync(host, post)).Should().Be("none");

        // A backfill queues the failed text again, and so does a save that changes other fields.
        (await PostExtractionTests.Extraction(host).BackfillAsync(new PostExtractionBackfillRequest())).ValueOrThrow().Should().Be(1);
        await PassDaysAsync(host, 1);
        await SaveAsync(host, "fw", Text, 5m);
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

    /// <summary>Counts the extraction calls; the tagging calls use the other system prompt.</summary>
    private static int Asked(TagsHost host) => host.Caller.Requests.Count(request => request.System == "Extract.");

    private static Task<string> AnswerAsync(TagsHost host, Guid postId) =>
        host.ScalarAsync<string>("SELECT status || ':' || error FROM scfd.post_extractions WHERE post_id=@post", ("post", postId));

    private static Task<CaptureSaveResult> SaveAsync(TagsHost host, string key, string text, decimal? price = null)
    {
        string title = $"Tashkent Fashion Week {key}", keyed = $"{text} {key}";

        return host.SaveAsync(key, title, keyed, envelope: PostStoreTests.Envelope(title, keyed) with
        {
            Prices = price is { } amount ? [new() { Amount = amount, Currency = "USD", RoleType = PriceRoleType.Listed }] : [],
        }, page: $"{title} {keyed} {price}");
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
