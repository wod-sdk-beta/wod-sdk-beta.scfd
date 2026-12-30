using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Integration.Subjects;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.PostExtraction;
using Scfd.Tests.Integration.Tagging;
using Microsoft.Extensions.DependencyInjection;
using WoD.Sdk.Beta.Be.Ai.Evals;
using WoD.Sdk.Beta.Be.Ai.Prices;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Integration.Reprocessing;

/// <summary>The AI passes' operator controls over PostgreSQL with the real AI module and a scripted caller.</summary>
public sealed class ReprocessingTests
{
    private const string Title = "Tashkent Fashion Week";
    private const string Text = "Moda haftaligi 12-14 dekabr kunlari Uzexpocentre'da bo'ladi. Kirish 50 000 so'm. "
        + "Dizaynerlar uchun ro'yxatdan o'tish 1 dekabrgacha davom etadi.";
    private const string ExtractUser = "{{title}}\n{{text}}\n{{dates}}\n{{prices}}\n{{subjectType}}\n{{domains}}\n{{timeframe}}\n{{titleEn}}";
    private const string WorkCount = "SELECT count(*) FROM scfd.post_work WHERE post_id=@post AND kind=@kind";

    [Fact]
    public async Task Workers_ShouldSkipManualAndOffContentSources_WhileANamedRunStillServesManual()
    {
        await using var host = await StartAsync();
        var queued = await host.SaveAsync("queued", Title, Text);

        (await WorkAsync(host, queued.Post.Id, "post-tags")).Should().Be(1, "the source is automatic");

        await ModeAsync(host, host.ContentSourceId, ModelProcessingModeType.Manual);

        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        (await WorkAsync(host, queued.Post.Id, "post-tags")).Should().Be(0, "the worker reads the mode now and drops the row");

        var later = await host.SaveAsync("later", "A fair", "A textile fair.");

        (await WorkAsync(host, later.Post.Id, "post-tags")).Should().Be(0, "a manual source queues nothing on a write");
        (await host.Tags.BackfillAsync(new PostTagsBackfillRequest())).ValueOrThrow().Should().Be(0);
        host.Caller.Requests.Should().BeEmpty();

        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.RunAsync(later.Post.Id)).ValueOrThrow().Status.Should().Be(ExtractionStatus.Done, "an operator names the post");

        await ModeAsync(host, host.ContentSourceId, ModelProcessingModeType.Off);

        (await host.Tags.RunAsync(later.Post.Id)).Should().BeOfType<Result<PostTagsRunModel>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.Forbidden);

        await host.ExecuteAsync("""
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before,is_explicit)
            SELECT id,'post-tags',sha256('x'::bytea),@now,@now,true FROM scfd.posts WHERE id=@post
            """, ("post", queued.Post.Id), ("now", host.Clock.GetUtcNow()));

        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        (await WorkAsync(host, queued.Post.Id, "post-tags")).Should().Be(0, "even a named row never runs under off");
        host.Caller.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task Rerun_ShouldRunNamedPostsAndListedContentSourcesUnderManual_RefuseOff_AndLeaveManualOutOfAllContentSources()
    {
        await using var host = await StartAsync();
        var manualContentSource = await host.ContentSourceAsync("manual.example");
        var offContentSource = await host.ContentSourceAsync("off.example");
        await ModeAsync(host, manualContentSource, ModelProcessingModeType.Manual);
        await ModeAsync(host, offContentSource, ModelProcessingModeType.Off);
        var manual = await host.SaveAsync("m", Title, Text, manualContentSource, "manual.example");
        var off = await host.SaveAsync("o", "Bridal show", "Kelinlik liboslari ko'rgazmasi.", offContentSource, "off.example");

        var named = (await Reruns(host).RerunAsync(new PostRerunRequest
        {
            PostIds = [manual.Post.Id, off.Post.Id, Guid.NewGuid()], UseCases = [PostTagsConstants.UseCase], RequestedBy = "test",
        })).ValueOrThrow();

        named.Scope.Should().Be("posts");
        named.RunId.Should().NotBeNull();
        named.Queued.Should().Be(1);
        named.Refused.Should().Be(1);
        named.ByUseCase[PostTagsConstants.UseCase].NotEligible.Should().Be(1, "the third post does not exist");
        named.Skipped.Should().Be(1);
        (await host.ScalarAsync<string>("SELECT run_id::text || '|' || is_explicit FROM scfd.post_work WHERE post_id=@post",
            ("post", manual.Post.Id))).Should().Be($"{named.RunId:D}|true");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        (await host.ScalarAsync<string>("SELECT status FROM scfd.post_tags WHERE post_id=@post", ("post", manual.Post.Id))).Should().Be("done");

        var byContentSource = (await Reruns(host).RerunAsync(new PostRerunRequest
        {
            ContentSourceIds = [manualContentSource, offContentSource], UseCases = [PostTagsConstants.UseCase],
        })).ValueOrThrow();

        byContentSource.Scope.Should().Be("sources");
        byContentSource.Queued.Should().Be(1, "listing a manual source is an explicit choice, like naming its posts");
        byContentSource.ByUseCase[PostTagsConstants.UseCase].Manual.Should().Be(0);
        byContentSource.Refused.Should().Be(1, "an off source is refused whatever the scope");
        (await host.ScalarAsync<string>("SELECT run_id::text || '|' || is_explicit FROM scfd.post_work WHERE post_id=@post",
            ("post", manual.Post.Id))).Should().Be($"{byContentSource.RunId:D}|true");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        (await WorkAsync(host, manual.Post.Id, "post-tags")).Should().Be(0, "the worker runs the listed source's explicit row");
        (await host.ScalarAsync<string>("SELECT status FROM scfd.post_tags WHERE post_id=@post", ("post", manual.Post.Id))).Should().Be("done");

        var everything = (await Reruns(host).RerunAsync(new PostRerunRequest { ShouldIncludeAllContentSources = true, UseCases = [PostTagsConstants.UseCase] }))
            .ValueOrThrow();

        everything.Scope.Should().Be("all");
        everything.Queued.Should().Be(0);
        everything.ByUseCase[PostTagsConstants.UseCase].Manual.Should().Be(1, "only a run over every source leaves manual out");
        everything.Skipped.Should().Be(1);
        everything.Refused.Should().Be(1);
    }

    [Fact]
    public async Task Rerun_ShouldKeepToOlderPromptVersionsAndTheSinceFilter()
    {
        await using var host = await StartAsync();
        var first = await host.SaveAsync("first", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        await host.Tags.ProcessDueAsync();
        host.Clock.Advance(TimeSpan.FromHours(1));
        var cutoff = host.Clock.GetUtcNow();
        var second = await host.SaveAsync("second", "Textile expo", "To'qimachilik ko'rgazmasi dekabrda.");
        var third = await host.SaveAsync("third", "Bridal show", "Kelinlik liboslari ko'rgazmasi.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()), ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        await host.Tags.ProcessDueAsync();
        await SavePromptAsync(host, PostTagsConstants.UseCase, "Version 2. " + TagsHost.SystemTemplate, TagsHost.UserTemplate);

        var renewed = (await Reruns(host).RerunAsync(new PostRerunRequest { PostIds = [third.Post.Id] })).ValueOrThrow();

        renewed.UseCases.Should().Equal("post-tags", "extract-event", "extract-listing");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(topics: ["bridal"])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        (await host.ScalarAsync<int>("SELECT prompt_version FROM scfd.post_tags WHERE post_id=@post", ("post", third.Post.Id))).Should().Be(2);

        var older = (await Reruns(host).RerunAsync(new PostRerunRequest
        {
            ShouldIncludeAllContentSources = true, UseCases = [PostTagsConstants.UseCase], PromptBefore = 2, IsDryRun = true,
        })).ValueOrThrow();

        older.Queued.Should().Be(2, "the third post's answer already comes from version 2");

        var recent = (await Reruns(host).RerunAsync(new PostRerunRequest
        {
            ContentSourceIds = [host.ContentSourceId], UseCases = [PostTagsConstants.UseCase], PromptBefore = 2, SinceUtc = cutoff, IsDryRun = true,
        })).ValueOrThrow();

        recent.Queued.Should().Be(1, "only the second post changed since the cutoff and holds a version 1 answer");

        var none = (await Reruns(host).RerunAsync(new PostRerunRequest
        {
            PostIds = [first.Post.Id, second.Post.Id], UseCases = [PostExtractionConstants.EventUseCase], IsDryRun = true,
        })).ValueOrThrow();

        none.ByUseCase[PostExtractionConstants.EventUseCase].Queued.Should().Be(2, "a named post with event tags extracts whatever the demand");
    }

    [Fact]
    public async Task DryRun_ShouldCountAndEstimateTheCostWithoutWritingAnything()
    {
        await using var host = await StartAsync();
        (await host.Scoped.GetRequiredService<IModelPricesBroker>().PutAsync(new ModelPriceModel
        {
            Provider = "anthropic", Model = "claude-haiku-5-5", EffectiveFromUtc = host.Clock.GetUtcNow().AddDays(-1),
            InputPerMTokMicroUsd = 1_000_000, OutputPerMTokMicroUsd = 5_000_000,
        })).ValueOrThrow();
        await host.SaveAsync("one", Title, Text);
        await host.SaveAsync("two", "Textile expo", "To'qimachilik ko'rgazmasi dekabrda.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()), ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(2);

        var dry = (await Reruns(host).RerunAsync(new PostRerunRequest
        {
            ShouldIncludeAllContentSources = true, UseCases = [PostTagsConstants.UseCase], IsDryRun = true,
        })).ValueOrThrow();

        dry.IsDryRun.Should().BeTrue();
        dry.RunId.Should().BeNull();
        dry.Queued.Should().Be(2);
        var tags = dry.ByUseCase[PostTagsConstants.UseCase];
        tags.Model.Should().Be("anthropic/claude-haiku-5-5");
        tags.CostBasis.Should().Be(2);
        tags.CostPerPostMicroUsd.Should().Be(200, "100 input tokens at $1 and 20 output tokens at $5 per million");
        tags.EstimatedCostMicroUsd.Should().Be(400);
        dry.EstimatedCostMicroUsd.Should().Be(400);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work")).Should().Be(0);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.processing_runs")).Should().Be(0);
        host.Caller.Requests.Should().HaveCount(2);
    }

    [Fact]
    public async Task Rerun_ShouldReplaceTheTags_ThenTheExtractionItsEventKindAndSubjectsShouldFollow()
    {
        await using var host = await StartAsync(subjects: true, PostExtractionTests.Want("event", "style-fashion"));
        var saved = await host.SaveAsync("fw", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()), ScriptedAiModelCaller.Answer(PostExtractionTests.EventAnswer()));
        await host.Tags.ProcessDueAsync();

        (await Extraction(host).ProcessDueAsync()).Should().Be(1);
        (await Subjects(host).ProcessDueAsync()).Should().Be(1);

        var before = (await host.Posts.GetPostAsync(saved.Post.Id)).ValueOrThrow();

        before.Base.FormatType.Should().Be("runway");

        await SavePromptAsync(host, PostTagsConstants.UseCase, "Version 2. " + TagsHost.SystemTemplate, TagsHost.UserTemplate);

        var run = (await Reruns(host).RerunAsync(new PostRerunRequest { PostIds = [saved.Post.Id], UseCases = [PostTagsConstants.UseCase] }))
            .ValueOrThrow();
        var runId = run.RunId!.Value;
        var waiting = (await Reruns(host).GetRunAsync(runId)).ValueOrThrow();

        waiting.IsDone.Should().BeFalse();
        waiting.Remaining["post-tags"].Waiting.Should().Be(1);
        waiting.Requested["post-tags"].Queued.Should().Be(1);

        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(domains: [new { node = "style-fashion/womens-fashion", primary = true }])));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        (await host.ScalarAsync<string>("SELECT prompt_version || '|' || (domains->0->>'node') FROM scfd.post_tags WHERE post_id=@post",
            ("post", saved.Post.Id))).Should().Be("2|style-fashion/womens-fashion", "the done answer for the same content is replaced");

        var retagged = (await host.Posts.GetPostAsync(saved.Post.Id)).ValueOrThrow();

        retagged.Revision.Should().BeGreaterThan(before.Revision);
        retagged.Base.Tags.Select(tag => tag.Tag).Should().Contain("domain:style-fashion/womens-fashion");
        retagged.Base.Tags.Should().Contain(tag => tag.Version == "post-tags@2");
        (await host.ScalarAsync<string>("SELECT run_id::text FROM scfd.post_work WHERE post_id=@post AND kind='extract-event'",
            ("post", saved.Post.Id))).Should().Be(runId.ToString("D"), "the extraction follows the changed tags, over its done answer");

        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(PostExtractionTests.EventAnswer().Replace("\"runway\"", "\"festival\"", StringComparison.Ordinal)));
        (await Extraction(host).ProcessDueAsync()).Should().Be(1);
        (await host.ScalarAsync<string>("SELECT answer->>'formatType' FROM scfd.post_extractions WHERE post_id=@post", ("post", saved.Post.Id)))
            .Should().Be("festival");
        (await host.Posts.GetPostAsync(saved.Post.Id)).ValueOrThrow().Base.FormatType.Should().Be("festival");
        (await WorkAsync(host, saved.Post.Id, SubjectConstants.WorkKind)).Should().Be(1);
        (await Reruns(host).GetRunAsync(runId)).ValueOrThrow().Remaining.Keys.Should().Equal(SubjectConstants.WorkKind);

        (await Subjects(host).ProcessDueAsync()).Should().Be(1);

        var done = (await Reruns(host).GetRunAsync(runId)).ValueOrThrow();

        done.IsDone.Should().BeTrue();
        done.Remaining.Should().BeEmpty();
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_relations WHERE post_id=@post", ("post", saved.Post.Id))).Should().Be(1);
    }

    [Fact]
    public async Task GetRun_ShouldShowARowGivenUpAsParked_UntilANewRunQueuesItAgain()
    {
        await using var host = await StartAsync();
        var saved = await host.SaveAsync("fw", Title, Text);
        var request = new PostRerunRequest { PostIds = [saved.Post.Id], UseCases = [PostTagsConstants.UseCase] };
        var runId = (await Reruns(host).RerunAsync(request)).ValueOrThrow().RunId!.Value;
        host.Caller.Respond = _ => ScriptedAiModelCaller.Error(AiErrorKind.BadRequest);
        for (int day = 0; day < 20; day++)
        {
            await host.Tags.ProcessDueAsync();
            host.Clock.Advance(TimeSpan.FromDays(1.1));
        }

        var status = (await Reruns(host).GetRunAsync(runId)).ValueOrThrow();

        status.IsDone.Should().BeFalse("the queue still holds the row");
        var tags = status.Remaining[PostTagsConstants.UseCase];
        (tags.Waiting, tags.Running, tags.Retrying, tags.Parked).Should().Be((0, 0, 0, 1));
        tags.Errors.Should().BeEmpty("they are the retrying rows'");
        tags.ParkedPosts.Should().ContainSingle()
            .Which.Should().Be(new PostRerunParkedPost { PostId = saved.Post.Id, FailureCount = 12, Reason = "badRequest" });

        var again = (await Reruns(host).RerunAsync(request)).ValueOrThrow().RunId!.Value;

        var renewed = (await Reruns(host).GetRunAsync(again)).ValueOrThrow().Remaining[PostTagsConstants.UseCase];
        (renewed.Waiting, renewed.Parked).Should().Be((1, 0));
    }

    [Fact]
    public async Task GetStatus_ShouldCountAParkedPost_WhenNoRerunEverQueuedIt()
    {
        await using var host = await StartAsync();
        await host.SaveAsync("fw", Title, Text);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Error(AiErrorKind.BadRequest);
        for (int day = 0; day < 20; day++)
        {
            await host.Tags.ProcessDueAsync();
            host.Clock.Advance(TimeSpan.FromDays(1.1));
        }

        var parked = (await Reruns(host).GetStatusAsync()).Parked;
        string plan = await QueryPlan.ReadAsync(host.ConnectionString, PostgresReprocessingRepository.ParkedSql,
            ("kinds", PostReprocessingConstants.UseCases.ToArray()));

        parked.Should().BeEquivalentTo(new Dictionary<string, long> { ["post-tags"] = 1, ["extract-event"] = 0, ["extract-listing"] = 0 });
        plan.Should().Contain("ix_post_work_due");
    }

    [Fact]
    public async Task GetStatus_ShouldCountNoParkedPass_ThatItsPostNeedsNoMore()
    {
        await using var host = await StartAsync(wanted: new PostExtractionWant { SubjectType = "event", Domain = "style-fashion" });
        var edited = await host.SaveAsync("fw", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);
        var merged = await host.SaveAsync("copy", "Book fair", "Kitob yarmarkasi 3 dekabr kuni bo'ladi.");
        host.Caller.Respond = _ => ScriptedAiModelCaller.Error(AiErrorKind.BadRequest);
        for (int day = 0; day < 20; day++)
        {
            await host.Tags.ProcessDueAsync();
            await Extraction(host).ProcessDueAsync();
            host.Clock.Advance(TimeSpan.FromDays(1.1));
        }
        (await Reruns(host).GetStatusAsync()).Parked.Should().BeEquivalentTo(
            new Dictionary<string, long> { ["post-tags"] = 1, ["extract-event"] = 1, ["extract-listing"] = 0 });

        (await host.Posts.MergeAsync(edited.Post.Id, merged.Post.Id)).ValueOrThrow();
        await host.SaveAsync("fw", "2-room flat", "Ijaraga 2 xonali kvartira.");
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: "listing", domains: [new { node = "real-estate", primary = true }]));
        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        (await Reruns(host).GetStatusAsync()).Parked.Should().BeEquivalentTo(
            new Dictionary<string, long> { ["post-tags"] = 0, ["extract-event"] = 0, ["extract-listing"] = 0 },
            "one post is merged away and the other's text is another one now, so no re-run could try either pass again");
    }

    [Fact]
    public async Task Rerun_ShouldQueueAWantedPair_ForEveryPostWhoseTagsMatch()
    {
        var demand = new SwitchableDemand();
        await using var host = await StartAsync(demand);
        var tenantContentSource = (await host.Registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("other.example", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await host.Registry.Declarer().PublisherKeyAsync("other.example") },
        })).ValueOrThrow().Id;
        var pooled = await host.SaveAsync("a", Title, Text);
        var capture = new Capture
        {
            ExternalKey = "b", Url = "https://other.example/b", RequestUrl = "https://other.example/b", FinalUrl = "https://other.example/b",
            CapturedAtUtc = host.Clock.GetUtcNow(), Body = System.Text.Encoding.UTF8.GetBytes($"{Title} two\n{Text} two"),
            ContentProjection = $"{Title} two\n{Text} two", HttpStatus = 200, ContentType = "text/html",
        };
        var tenants = (await host.Posts.SaveCaptureAsync(tenantContentSource, null, capture, PostStoreTests.Envelope($"{Title} two", $"{Text} two"))).ValueOrThrow();
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()), ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(2);

        demand.Wanted = [PostExtractionTests.Want("event", "style-fashion")];
        var configured = (await Reruns(host).RerunAsync(new PostRerunRequest { ShouldIncludeAllContentSources = true, UseCases = [PostExtractionConstants.EventUseCase] }))
            .ValueOrThrow();

        configured.Queued.Should().Be(2, "a wanted pair applies to every source");
        (await RunRowsAsync(host, configured.RunId!.Value, pooled.Post.Id)).Should().Be(1);
        (await RunRowsAsync(host, configured.RunId!.Value, tenants.Post.Id)).Should().Be(1);
    }

    [Fact]
    public async Task Rerun_ShouldAnswerTheTimeItsLaterReadCarries()
    {
        await using var host = await StartAsync();
        var saved = await host.SaveAsync("timed", Title, Text);
        // Seven ticks are finer than the microsecond PostgreSQL keeps.
        host.Clock.Advance(TimeSpan.FromTicks(7));

        var started = (await Reruns(host).RerunAsync(new PostRerunRequest { PostIds = [saved.Post.Id], UseCases = [PostTagsConstants.UseCase] }))
            .ValueOrThrow();

        (await Reruns(host).GetRunAsync(started.RunId!.Value)).ValueOrThrow().CreatedAtUtc.Should().Be(started.CreatedAtUtc);
    }

    [Fact]
    public async Task Rerun_ShouldKeepARequesterNameAtTheLimit_AndRefuseALongerOne()
    {
        await using var host = await StartAsync();
        var saved = await host.SaveAsync("named", Title, Text);
        string name = new string('x', PostReprocessingConstants.MaxRequestedByLength - 2) + "\U0001F600";
        var request = new PostRerunRequest { PostIds = [saved.Post.Id], UseCases = [PostTagsConstants.UseCase] };

        var started = (await Reruns(host).RerunAsync(request with { RequestedBy = " " + name + " " })).ValueOrThrow();
        var refused = await Reruns(host).RerunAsync(request with { RequestedBy = name + "y" });

        (await Reruns(host).GetRunAsync(started.RunId!.Value)).ValueOrThrow().RequestedBy.Should().Be(name);
        refused.Should().BeOfType<Result<PostRerunModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Validation);
    }

    [Fact]
    public async Task Rerun_ShouldRefuseMalformedRequests_AndTaggingOff()
    {
        await using var host = await StartAsync();
        var reruns = Reruns(host);
        foreach (var request in new[]
                 {
                     new PostRerunRequest(),
                     new PostRerunRequest { ShouldIncludeAllContentSources = true, ContentSourceIds = [host.ContentSourceId] },
                     new PostRerunRequest { ShouldIncludeAllContentSources = true, UseCases = ["rental-terms"] },
                     new PostRerunRequest { ShouldIncludeAllContentSources = true, PromptBefore = 0 },
                     new PostRerunRequest { PostIds = [.. Enumerable.Range(0, 1001).Select(_ => Guid.NewGuid())] },
                 })
            (await reruns.RerunAsync(request)).Should().BeOfType<Result<PostRerunModel>.Failure>()
                .Which.Error.Type.Should().Be(AppErrorType.Validation);
        (await reruns.GetRunAsync(Guid.NewGuid())).Should().BeOfType<Result<PostRerunStatusModel>.Failure>()
            .Which.Error.Type.Should().Be(AppErrorType.NotFound);

        await using var off = await StartAsync(enabled: false);

        (await Reruns(off).RerunAsync(new PostRerunRequest { ShouldIncludeAllContentSources = true })).Should().BeOfType<Result<PostRerunModel>.Failure>()
            .Which.Error.Message.Should().Contain("Tagging is off");
        (await Reruns(off).RerunAsync(new PostRerunRequest { ShouldIncludeAllContentSources = true, UseCases = [PostExtractionConstants.EventUseCase] }))
            .Should().BeOfType<Result<PostRerunModel>.Success>("an extraction re-run needs no tagging");
    }

    [Fact]
    public async Task SubjectContentSource_ShouldResolveTheExtractionInputsExactlyAsThePassBuildsThem()
    {
        await using var host = await StartAsync(subjects: false, PostExtractionTests.Want("event", "style-fashion"));
        var saved = await host.SaveAsync("fw", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()), ScriptedAiModelCaller.Answer(PostExtractionTests.EventAnswer()));
        await host.Tags.ProcessDueAsync();
        await Extraction(host).ProcessDueAsync();
        var sent = host.Caller.Requests.Last().User;
        var post = (await host.Posts.GetPostAsync(saved.Post.Id)).ValueOrThrow();
        var source = host.Scoped.GetServices<IEvalSubjectSource>().Single(candidate => candidate.Prefix == "scfd:post:");

        var resolved = await source.ResolveAsync(PostExtractionConstants.EventUseCase, $"scfd:post:{saved.Post.Id:D}@{post.Revision}");

        resolved.Should().NotBeNull();
        Render(ExtractUser, resolved!).Should().Be(sent);
        resolved!["subjectType"].Should().Be("event");
        resolved.Keys.Should().BeEquivalentTo([.. PostExtractionDefinitions.Variables, "eventFormats"]);
        resolved["eventFormats"].Should().Be(PostExtractionDefinitions.EventFormatDefinitions);
        (await source.ResolveAsync(PostExtractionConstants.ListingUseCase, $"scfd:post:{saved.Post.Id:D}"))
            .Should().BeNull("the post is tagged an event");
        (await source.ResolveAsync(PostTagsConstants.UseCase, $"scfd:post:{saved.Post.Id:D}"))!["title"].Should().Be(Title);

        await ModeAsync(host, host.ContentSourceId, ModelProcessingModeType.Manual);

        (await source.ResolveAsync(PostExtractionConstants.EventUseCase, $"scfd:post:{saved.Post.Id:D}")).Should().NotBeNull();

        await ModeAsync(host, host.ContentSourceId, ModelProcessingModeType.Off);

        (await source.ResolveAsync(PostExtractionConstants.EventUseCase, $"scfd:post:{saved.Post.Id:D}")).Should().BeNull();
    }

    [Fact]
    public async Task EvalSet_ShouldSampleStoredPostsWithUnreviewedExpectedAnswers()
    {
        await using var host = await StartAsync();
        await host.SaveAsync("one", Title, Text);
        await host.SaveAsync("two", "Textile expo", "To'qimachilik ko'rgazmasi dekabrda.");
        await host.SaveAsync("three", "Bridal show", "Kelinlik liboslari ko'rgazmasi.");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()), ScriptedAiModelCaller.Answer(TagsHost.Answer()),
            ScriptedAiModelCaller.Answer(TagsHost.Answer()));
        (await host.Tags.ProcessDueAsync()).Should().Be(3);
        var request = new PostEvalSetRequest
        {
            Set = "fashion-tags", UseCase = PostTagsConstants.UseCase, Sample = 2, Seed = 7, Expected = "current", ScoreFields = ["subjectType"],
        };

        var built = (await Reruns(host).BuildEvalSetAsync(request)).ValueOrThrow();

        built.IsCreated.Should().BeTrue();
        built.Sampled.Should().Be(2);
        built.Added.Should().Be(2);
        var evals = host.Scoped.GetRequiredService<IEvalsBroker>();
        (await evals.GetSetAsync("fashion-tags")).ValueOrThrow().ScoreFields.Should().Equal("subjectType");

        var items = (await evals.ListItemsAsync("fashion-tags")).ValueOrThrow();

        items.Should().HaveCount(2).And.OnlyContain(item => item.Tags.Contains("unreviewed") && item.LabelledBy == "scfd:current-answer"
            && item.Subject!.StartsWith("scfd:post:", StringComparison.Ordinal) && item.Input.ContainsKey("taxonomy"));
        using (var expected = JsonDocument.Parse(items[0].Expected))
        {
            expected.RootElement.GetProperty("subjectType").GetString().Should().Be("event");
            expected.RootElement.GetProperty("confidence").GetRawText().Should().Be("0.9", "the model writes 0.9, never 0.900");
        }

        var again = (await Reruns(host).BuildEvalSetAsync(request)).ValueOrThrow();

        again.Added.Should().Be(0, "the same seed draws the same posts, already in the set");
        again.Skipped.Should().Be(2);

        var rest = (await Reruns(host).BuildEvalSetAsync(request with { Sample = 5, Expected = "empty" })).ValueOrThrow();

        rest.Added.Should().Be(1);
        (await evals.ListItemsAsync("fashion-tags")).ValueOrThrow().Single(item => item.Id == rest.ItemIds[0]).Expected.Should().Be("{}");
        (await Reruns(host).BuildEvalSetAsync(request with { UseCase = PostExtractionConstants.ListingUseCase }))
            .Should().BeOfType<Result<PostEvalSetModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Conflict);
        (await Reruns(host).BuildEvalSetAsync(request with { Set = "Not A Key" }))
            .Should().BeOfType<Result<PostEvalSetModel>.Failure>().Which.Error.Type.Should().Be(AppErrorType.Validation);
    }

    private static async Task<TagsHost> StartAsync(bool subjects = false, params PostExtractionWant[] wanted) =>
        await StartAsync(enabled: true, subjects, wanted);

    private static async Task<TagsHost> StartAsync(
        bool enabled,
        bool subjects = false,
        params PostExtractionWant[] wanted) =>
        await RegisterExtractionAsync(await TagsHost.StartAsync(enabled, configure: services =>
        {
            services.AddScfdPostExtraction().Configure(options => options.Wanted = [.. wanted]);
            services.AddScfdSubjects().Configure(options => options.Enabled = subjects);
            services.AddScfdPostReprocessing();
        }));

    private static async Task<TagsHost> StartAsync(IPostExtractionDemand demand) =>
        await RegisterExtractionAsync(await TagsHost.StartAsync(configure: services =>
        {
            services.AddSingleton(demand);
            services.AddScfdPostExtraction();
            services.AddScfdSubjects().Configure(options => options.Enabled = false);
            services.AddScfdPostReprocessing();
        }));

    private static async Task<TagsHost> RegisterExtractionAsync(TagsHost host)
    {
        foreach (var useCase in PostExtractionConstants.UseCases)
        {
            (await host.Scoped.GetRequiredService<IPromptsBroker>().PutUseCaseAsync(new UseCaseModel
            {
                Key = useCase, PromptMode = PromptMode.Versioned, OutputSchema = PostExtractionDefinitions.OutputSchema(useCase), KeepOutputs = true,
            })).ValueOrThrow();
            await SavePromptAsync(host, useCase, "Extract.", ExtractUser);
        }

        return host;
    }

    private static async Task SavePromptAsync(
        TagsHost host,
        string useCase,
        string system,
        string user) =>
        (await host.Scoped.GetRequiredService<IPromptsBroker>().SavePromptAsync(new PromptDraft
        {
            UseCase = useCase, SystemTemplate = system, UserTemplate = user, By = "test",
        })).ValueOrThrow();

    private static async Task ModeAsync(
        TagsHost host,
        Guid contentSourceId,
        ModelProcessingModeType mode) =>
        (await ContentSourceRunControls.SetAsync(host.Scoped, contentSourceId, mode: mode)).ValueOrThrow().ModelProcessingModeType.Should().Be(mode);

    private static IPostReprocessingBroker Reruns(TagsHost host) => host.Scoped.GetRequiredService<IPostReprocessingBroker>();

    private static IPostExtractionBroker Extraction(TagsHost host) => host.Scoped.GetRequiredService<IPostExtractionBroker>();

    private static ISubjectBroker Subjects(TagsHost host) => host.Scoped.GetRequiredService<ISubjectBroker>();

    private static Task<long> WorkAsync(
        TagsHost host,
        Guid postId,
        string kind) => host.ScalarAsync<long>(WorkCount, ("post", postId), ("kind", kind));

    private static Task<long> RunRowsAsync(
        TagsHost host,
        Guid runId,
        Guid postId) =>
        host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE run_id=@run AND post_id=@post AND kind='extract-event'",
            ("run", runId), ("post", postId));

    /// <summary>A demand whose pairs a test sets.</summary>
    private sealed class SwitchableDemand : IPostExtractionDemand
    {
        internal IReadOnlyList<PostExtractionWant> Wanted { get; set; } = [];

        public ValueTask<IReadOnlyList<PostExtractionWant>> WantedAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(Wanted);
    }

    private static string Render(string template, IReadOnlyDictionary<string, string?> variables) =>
        variables.Aggregate(template, (text, variable) => text.Replace("{{" + variable.Key + "}}", variable.Value, StringComparison.Ordinal));
}
