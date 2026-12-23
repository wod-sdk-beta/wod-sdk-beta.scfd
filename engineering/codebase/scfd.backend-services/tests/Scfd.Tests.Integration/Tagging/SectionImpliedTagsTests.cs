using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Integration.PostExtraction;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Subjects.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace Scfd.Tests.Integration.Tagging;

/// <summary>Posts whose sections all imply tags get them in code with the write, with no model call.</summary>
[Collection("Post delivery transactions")]
public sealed class SectionImpliedTagsTests
{
    private const string Title = "2 xonali kvartira";
    private const string Text = "Ijaraga 2 xonali kvartira. Narxi 500 USD oyiga. Depozit: 500 USD.";
    private const string ApartmentsUrl = "https://www.olx.uz/nedvizhimost/kvartiry/arenda-dolgosrochnaya/tashkent/?search%5Border%5D=created_at%3Adesc";
    private const string HousesUrl = "https://www.olx.uz/nedvizhimost/doma/arenda-dolgosrochnaya/tashkent/?search%5Border%5D=created_at%3Adesc";
    private const string OtherUrl = "https://www.olx.uz/nedvizhimost/commercial/?section=other";
    private const string GhostUrl = "https://www.olx.uz/nedvizhimost/ghost/?section=ghost";
    private const string Rule = "rule:section-implied@1";

    [Fact]
    public async Task Write_ShouldTagAnApartmentsAdInCode_AndQueueExtractionDirectly_UnderAuto()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host);
        var pipeline = await olx.PipelineAsync(ApartmentsUrl);
        var subscription = await SubscribeAsync(host, pipeline);

        var saved = await olx.SaveAsync(pipeline, "IDabcd", Title, Text);

        var post = saved.Post;
        post.Revision.Should().Be(1, "the rule tags are part of the write that creates the post");
        post.Base.Tags.Select(tag => tag.Tag).Should().Equal("type:listing", "domain:real-estate/apartments", "domain:real-estate");
        post.Base.Tags.Should().OnlyContain(tag => tag.TierLevel == ExtractionTierLevel.Rules && tag.Version == "section-implied@1" && tag.Score == null);
        post.Base.Extras.Keys.Should().NotContain("postTags", "a rule writes no English title");
        post.Base.FormatType.Should().BeNull("a listing has no event kind");

        (await WorkAsync(host, post.Id, "post-tags")).Should().Be(0, "no tagging call is queued");
        (await WorkAsync(host, post.Id, "extract-listing")).Should().Be(1, "extraction is queued on the write");
        (await host.ScalarAsync<string>("""
            SELECT status || '|' || subject_type || '|' || (domains->0->>'node') || '|' || (domains->0->>'primary') || '|' || timeframe_type || '|'
                || (model IS NULL) || '|' || (prompt_version IS NULL) || '|' || (inference_id IS NULL) || '|' || (title_en IS NULL)
                || '|' || (topics = '{}') || '|' || prompt_hash || '|' || revision
            FROM scfd.post_tags WHERE post_id=@post
            """, ("post", post.Id))).Should().Be($"done|listing|real-estate/apartments|true|evergreen|true|true|true|true|true|{Rule}|1");
        (await host.Tags.ProcessDueAsync()).Should().Be(0);
        host.Caller.Requests.Should().BeEmpty("no model is called for the tags");
        var overview = host.Scoped.GetRequiredService<IContentSourceOverviewBroker>();
        var listed = PostHost.Value(await overview.QueryContentSourceProcessedAsync(olx.ContentSourceId, new()));
        var tagsAnswer = listed.Items.Should().ContainSingle().Which.Tags.Answer;
        tagsAnswer.Rule.Should().Be("section-implied@1");
        tagsAnswer.Provider.Should().BeNull();
        tagsAnswer.Model.Should().BeNull();

        var details = PostHost.Value(await overview.GetContentSourceProcessedPostAsync(olx.ContentSourceId, post.Id));

        details.Passes.Should().ContainSingle().Which.Answer.Should().Be(tagsAnswer);

        var events = Events(await PullAsync(host, subscription, 1));

        events.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew);
        events[0].Revision.Should().Be(1);
        events[0].Data!.Value.GetProperty("base").GetProperty("tags").GetArrayLength().Should().Be(3, "post.new already carries the rule tags");
    }

    [Fact]
    public async Task Write_ShouldTagAHousesAdUnderItsOwnNode()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host);

        var saved = await olx.SaveAsync(await olx.PipelineAsync(HousesUrl), "IDhous", Title, Text);

        saved.Post.Base.Tags.Select(tag => tag.Tag).Should().Equal("type:listing", "domain:real-estate/houses", "domain:real-estate");
    }

    [Fact]
    public async Task Write_ShouldTagInCodeButQueueNothing_UnderManual_AndLetANamedRunExtract()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host, ModelProcessingModeType.Manual);

        var saved = await olx.SaveAsync(await olx.PipelineAsync(ApartmentsUrl), "IDmanu", Title, Text);

        saved.Post.Base.Tags.Should().HaveCount(3);
        (await WorkAsync(host, saved.Post.Id, "post-tags")).Should().Be(0);
        (await WorkAsync(host, saved.Post.Id, "extract-listing")).Should().Be(0, "manual queues only by a named run");
        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(0);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(PostExtractionTests.ListingAnswer()));

        var run = PostHost.Value(await PostExtractionTests.Extraction(host).RunAsync(saved.Post.Id));

        run.Status.Should().Be(ExtractionStatus.Done);
        run.UseCase.Should().Be("extract-listing");
        host.Caller.Requests.Should().HaveCount(1, "only the named run reached a model");
    }

    [Fact]
    public async Task Write_ShouldTagInCodeButQueueNothing_UnderOff_AndRefuseANamedRun()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host, ModelProcessingModeType.Off);

        var saved = await olx.SaveAsync(await olx.PipelineAsync(ApartmentsUrl), "IDoff0", Title, Text);

        saved.Post.Base.Tags.Should().HaveCount(3, "a rule sends nothing to a model, so the source mode does not keep it away");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE post_id=@post", ("post", saved.Post.Id))).Should().Be(0);
        (await PostExtractionTests.Extraction(host).RunAsync(saved.Post.Id)).Should().BeOfType<Result<PostExtractionRunModel>.Failure>();
        host.Caller.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Write_ShouldKeepTheModelPath_ForPostsNoSectionImpliesTagsFor()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host);

        var section = await olx.SaveAsync(await olx.PipelineAsync(OtherUrl), "IDothr", Title, Text);
        var plain = await host.SaveAsync("flat", Title, Text);

        foreach (var post in new[] { section.Post, plain.Post })
        {
            post.Base.Tags.Should().BeEmpty("the model has not tagged the post yet");
            (await WorkAsync(host, post.Id, "post-tags")).Should().Be(1, "tagging is queued as it was");
            (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_tags WHERE post_id=@post", ("post", post.Id))).Should().Be(0);
        }
    }

    [Fact]
    public async Task Write_ShouldKeepTheModelPath_WhenTheDeclaredNodeIsNotInTheTaxonomy()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host);

        var saved = await olx.SaveAsync(await olx.PipelineAsync(GhostUrl), "IDghst", Title, Text);

        saved.Post.Base.Tags.Should().BeEmpty();
        (await WorkAsync(host, saved.Post.Id, "post-tags")).Should().Be(1);
    }

    [Fact]
    public async Task Write_ShouldTagNothing_WhenTaggingIsOff()
    {
        await using var host = await StartAsync(enabled: false);
        var olx = await OlxAsync(host);

        var saved = await olx.SaveAsync(await olx.PipelineAsync(ApartmentsUrl), "IDnotg", Title, Text);

        saved.Post.Base.Tags.Should().BeEmpty("with Layer 1 off no tag is written, a rule's included");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE post_id=@post", ("post", saved.Post.Id))).Should().Be(0);
    }

    [Fact]
    public async Task ContentChange_ShouldTagTheNewTextInCode_AndQueueExtractionAgain()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host);
        var pipeline = await olx.PipelineAsync(ApartmentsUrl);
        var saved = await olx.SaveAsync(pipeline, "IDedit", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(PostExtractionTests.ListingAnswer()));
        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);

        host.Clock.Advance(TimeSpan.FromHours(1));
        var edited = await olx.SaveAsync(pipeline, "IDedit", Title, "Ijaraga 2 xonali kvartira. Narxi 450 USD oyiga. Depozit: 450 USD.");

        edited.Post.Id.Should().Be(saved.Post.Id);
        edited.Post.Revision.Should().Be(2);
        edited.Post.Base.Tags.Select(tag => tag.Tag).Should().Equal("type:listing", "domain:real-estate/apartments", "domain:real-estate");
        (await WorkAsync(host, saved.Post.Id, "post-tags")).Should().Be(0);
        (await WorkAsync(host, saved.Post.Id, "extract-listing")).Should().Be(1, "the new text has no answer yet");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_tags WHERE post_id=@post AND prompt_hash=@rule AND status='done'",
            ("post", saved.Post.Id), ("rule", Rule))).Should().Be(2, "one rule row per content");
    }

    [Fact]
    public async Task Worker_ShouldGiveAQueuedPostItsTagsInCode_NotAModelCall()
    {
        await using var host = await StartAsync(enabled: false);
        var olx = await OlxAsync(host);
        var pipeline = await olx.PipelineAsync(ApartmentsUrl);
        var subscription = await SubscribeAsync(host, pipeline);
        var quiet = await SubscribeAsync(host, pipeline, filterKey: QuietListingFilter.FilterKey);
        var saved = await olx.SaveAsync(pipeline, "IDlate", Title, Text);

        saved.Post.Base.Tags.Should().BeEmpty();
        host.Scoped.GetRequiredService<IOptions<PostTagsOptions>>().Value.Enabled = true;
        (await host.Tags.BackfillAsync(new PostTagsBackfillRequest())).ValueOrThrow().Should().Be(1);

        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        host.Caller.Requests.Should().BeEmpty("the section already says what the post is");

        var post = PostHost.Value(await host.Posts.GetPostAsync(saved.Post.Id));

        post.Base.Tags.Select(tag => tag.Tag).Should().Equal("type:listing", "domain:real-estate/apartments", "domain:real-estate");
        post.Revision.Should().Be(2, "tags an existing post gains are a revision, as any tag write is");
        (await WorkAsync(host, post.Id, "post-tags")).Should().Be(0);
        (await WorkAsync(host, post.Id, "extract-listing")).Should().Be(1);
        Events(await PullAsync(host, subscription, 2)).Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostChanged);
        Events(await PullAsync(host, quiet, 1)).Select(item => item.Type).Should().Equal([DeliveryEventType.PostNew],
            "a filter that ignores tag-only changes, as the marketplace one does, gets no post.changed for tags a backfill wrote");
    }

    [Fact]
    public async Task Retag_ShouldRaiseNoPostChangedForAFilterThatIgnoresTagOnlyChange_ButAnEditStillDoes()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host);
        var pipeline = await olx.PipelineAsync(OtherUrl);
        var plain = await SubscribeAsync(host, pipeline);
        var quiet = await SubscribeAsync(host, pipeline, filterKey: QuietListingFilter.FilterKey);
        var saved = await olx.SaveAsync(pipeline, "IDretg", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer("listing", [new { node = "real-estate/apartments", primary = true }], ["rent"], timeframe: "evergreen")));

        (await host.Tags.ProcessDueAsync()).Should().Be(1);

        PostHost.Value(await host.Posts.GetPostAsync(saved.Post.Id)).Revision.Should().Be(2, "a model's tags are a revision");
        Events(await PullAsync(host, plain, 2)).Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostChanged);
        Events(await PullAsync(host, quiet, 1)).Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew);

        host.Clock.Advance(TimeSpan.FromHours(1));
        await olx.SaveAsync(pipeline, "IDretg", Title, "Ijaraga 2 xonali kvartira. Narxi 450 USD oyiga. Depozit: 450 USD.");

        Events(await PullAsync(host, quiet, 2)).Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostChanged);
        Events(await PullAsync(host, quiet, 2))[1].Revision.Should().Be(3, "a new text is a content change and goes out");
    }

    [Fact]
    public async Task Selector_ShouldJudgeARuleTaggedAd_AndMatchItBySubjectType()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host);
        var pipeline = await olx.PipelineAsync(ApartmentsUrl);
        var listings = PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "haven-listings",
            Selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Listing] },
        }));
        var events = PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, Name = "events-only",
            Selector = new SubscriptionSelector { SubjectTypes = [SubjectType.Event] },
        }));

        var saved = await olx.SaveAsync(pipeline, "IDslct", Title, Text);

        var delivered = Events(await PullAsync(host, listings.Id, 1));

        delivered.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew);
        delivered[0].PostId.Should().Be(saved.Post.Id);
        delivered[0].Match.Should().NotBeNull();
        delivered[0].Match!.VerdictType.Should().Be(SelectorVerdictType.Match, "the rule's tags are an answer the selector reads");
        delivered[0].Match!.Clauses.Should().Equal("type:listing");
        Events(await PullAsync(host, events.Id)).Should().BeEmpty("the ad is judged a listing, not an event");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event WHERE subscription_id=@subscription",
            ("subscription", events.Id))).Should().Be(0);
    }

    [Fact]
    public async Task Write_ShouldTagInCodeButQueueNoExtraction_WhenNoDemandWantsThePair()
    {
        await using var host = await StartAsync(wanted: [PostExtractionTests.Want("event", "style-fashion")]);
        var olx = await OlxAsync(host);

        var saved = await olx.SaveAsync(await olx.PipelineAsync(ApartmentsUrl), "IDnowt", Title, Text);

        saved.Post.Base.Tags.Select(tag => tag.Tag).Should().Equal("type:listing", "domain:real-estate/apartments", "domain:real-estate");
        saved.Post.Base.Tags.Should().OnlyContain(tag => tag.TierLevel == ExtractionTierLevel.Rules);
        (await WorkAsync(host, saved.Post.Id, "post-tags")).Should().Be(0);
        (await WorkAsync(host, saved.Post.Id, "extract-listing")).Should().Be(0, "no demand wants listing + real-estate");
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE post_id=@post", ("post", saved.Post.Id))).Should().Be(0);
        host.Caller.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Report_ShouldCountModelAnswersOnly()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host);
        await olx.SaveAsync(await olx.PipelineAsync(ApartmentsUrl), "IDrprt", Title, Text);

        var report = PostHost.Value(await host.Tags.ReportAsync(host.Clock.GetUtcNow().AddDays(-1)));

        report.Statuses.Should().BeEmpty("a rule's tags are no model answer");
        report.SubjectTypes.Should().BeEmpty();
        report.Domains.Should().BeEmpty();
    }

    [Fact]
    public async Task Answer_ShouldReachTheSubscriptionsThatHoldThePost_AsPostExtractedWithTheListingAi()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host);
        var pipeline = await olx.PipelineAsync(ApartmentsUrl);
        var holder = await SubscribeAsync(host, pipeline);
        var saved = await olx.SaveAsync(pipeline, "IDdone", Title, Text);
        var late = await SubscribeAsync(host, pipeline, BackfillModeType.None);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(PostExtractionTests.ListingAnswer()));

        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);

        var events = Events(await PullAsync(host, holder, 2));

        events.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostExtracted);
        var extracted = events[1];
        extracted.PostId.Should().Be(saved.Post.Id);
        extracted.Revision.Should().Be(1, "the answer adds no revision");
        var ai = extracted.Data!.Value.GetProperty("base").GetProperty("extras").GetProperty("listingAi");
        ai.EnumerateObject().Select(property => property.Name)
            .Should().BeEquivalentTo(["schema", "promptVersion", "model", "costMicroUsd", "revision", "answer", "flags"]);
        ai.GetProperty("schema").GetString().Should().Be("extract-listing@2");
        ai.GetProperty("promptVersion").GetInt32().Should().Be(1);
        ai.GetProperty("model").GetString().Should().Be("anthropic/claude-haiku-5-5");
        ai.GetProperty("costMicroUsd").GetInt64().Should().BeGreaterThanOrEqualTo(0);
        ai.GetProperty("revision").GetInt32().Should().Be(1, "the revision the answer read");
        ai.GetProperty("answer").GetProperty("price").GetProperty("amount").GetDecimal().Should().Be(500m);
        ai.GetProperty("answer").GetProperty("propertyType").GetString().Should().Be("apartment");
        ai.GetProperty("flags").ValueKind.Should().Be(JsonValueKind.Array);
        ai.GetRawText().Should().NotContain("phone").And.NotContain("contacts").And.NotContain("sellerName");
        events[1].Data!.Value.GetProperty("base").GetProperty("tags").GetArrayLength().Should().Be(3);
        Events(await PullAsync(host, late)).Should().BeEmpty("a subscription that never held the post gets no answer for it");

        var stored = PostHost.Value(await host.Posts.GetPostAsync(saved.Post.Id));

        stored.Revision.Should().Be(1);
        stored.Base.Extras.Keys.Should().NotContain("listingAi", "the answer rides the event; the stored post never holds it");
        (await host.ScalarAsync<string>("SELECT status FROM scfd.post_extractions WHERE post_id=@post AND use_case='extract-listing'",
            ("post", saved.Post.Id))).Should().Be("done");
    }

    [Fact]
    public async Task Answer_ShouldSkipASubscription_WhenItIsNotActive()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host);
        var pipeline = await olx.PipelineAsync(ApartmentsUrl);
        var active = await SubscribeAsync(host, pipeline);
        var suspended = await SubscribeAsync(host, pipeline);
        var archived = await SubscribeAsync(host, pipeline);
        await olx.SaveAsync(pipeline, "IDidle", Title, Text);
        PostHost.Value(await host.Delivery.SetStateAsync(suspended, SubscriptionStatus.Suspended));
        PostHost.Value(await host.Delivery.SetStateAsync(archived, SubscriptionStatus.Archived));
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(PostExtractionTests.ListingAnswer()));

        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);

        // One transaction writes the answer to every holder, so the active log showing it settles the others.
        Events(await PullAsync(host, active, 2)).Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostExtracted);
        foreach (var idle in new[] { suspended, archived })
            Events(await PullAsync(host, idle, 1)).Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew);
    }

    [Fact]
    public async Task Answer_ShouldDeliverOnceAPromptVersionAndModel_AndAgainForAnotherModel()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host);
        var pipeline = await olx.PipelineAsync(ApartmentsUrl);
        var subscription = await SubscribeAsync(host, pipeline);
        var saved = await olx.SaveAsync(pipeline, "IDrrun", Title, Text);
        var extraction = PostExtractionTests.Extraction(host);

        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(PostExtractionTests.ListingAnswer()), ScriptedAiModelCaller.Answer(PostExtractionTests.ListingAnswer()));
        PostHost.Value(await extraction.RunAsync(saved.Post.Id));
        PostHost.Value(await extraction.RunAsync(saved.Post.Id));

        Events(await PullAsync(host, subscription, 2)).Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostExtracted);

        host.Scoped.GetRequiredService<IOptions<PostExtractionOptions>>().Value.Models = ["anthropic/claude-sonnet-5-5"];
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(PostExtractionTests.ListingAnswer()));
        PostHost.Value(await extraction.RunAsync(saved.Post.Id));

        var events = Events(await PullAsync(host, subscription, 3));

        events.Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew, DeliveryEventType.PostExtracted, DeliveryEventType.PostExtracted);
        events.Skip(1).Select(item => item.Revision).Should().OnlyContain(revision => revision == 1);
        events.Skip(1).Select(item => item.Data!.Value.GetProperty("base").GetProperty("extras").GetProperty("listingAi").GetProperty("model").GetString())
            .Should().Equal("anthropic/claude-haiku-5-5", "anthropic/claude-sonnet-5-5");
        events.Select(item => item.ItemId).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task Answer_ShouldDeliverNothing_WhenTheModelFails()
    {
        await using var host = await StartAsync();
        var olx = await OlxAsync(host);
        var pipeline = await olx.PipelineAsync(ApartmentsUrl);
        var subscription = await SubscribeAsync(host, pipeline);
        var saved = await olx.SaveAsync(pipeline, "IDfail", Title, Text);
        host.Caller.Enqueue(ScriptedAiModelCaller.Error(AiErrorKind.RateLimited));

        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);

        (await host.ScalarAsync<string>("SELECT status FROM scfd.post_extractions WHERE post_id=@post", ("post", saved.Post.Id))).Should().Be("failed");
        Events(await PullAsync(host, subscription, 1)).Select(item => item.Type).Should().Equal(DeliveryEventType.PostNew);
        PostHost.Value(await host.Posts.GetPostAsync(saved.Post.Id)).Revision.Should().Be(1);
    }

    private static async Task<TagsHost> StartAsync(bool enabled = true, PostExtractionWant[]? wanted = null)
    {
        var host = await TagsHost.StartAsync(enabled, configure: services =>
        {
            services.AddScfdContentSources();
            services.AddScfdPostExtraction().Configure(options => options.Wanted = [.. wanted ?? [PostExtractionTests.Want("listing", "real-estate")]]);
            services.AddSingleton<ISourceAdapter>(new OlxCatalog());
            services.AddSingleton<IDeliveryPostFilter>(new QuietListingFilter());
        });
        var prompts = host.Scoped.GetRequiredService<IPromptsBroker>();
        foreach (var useCase in PostExtractionConstants.UseCases)
        {
            (await prompts.PutUseCaseAsync(new UseCaseModel
            {
                Key = useCase, PromptMode = PromptMode.Versioned, OutputSchema = PostExtractionDefinitions.OutputSchema(useCase), KeepOutputs = true,
            })).ValueOrThrow();
            (await prompts.SavePromptAsync(new PromptDraft { UseCase = useCase, SystemTemplate = "Extract.", UserTemplate = "{{title}}\n{{text}}", By = "test" }))
                .ValueOrThrow();
        }

        return host;
    }

    private static async Task<Olx> OlxAsync(TagsHost host, ModelProcessingModeType mode = ModelProcessingModeType.Auto)
    {
        var source = PostHost.Value(await host.Registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("olx.uz", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await host.Registry.Declarer().PublisherKeyAsync("olx.uz") },
            ModelProcessingModeType = mode,
        }));

        return new Olx(host, source.Id);
    }

    private static async Task<Guid> SubscribeAsync(TagsHost host, Guid pipeline, BackfillModeType backfill = BackfillModeType.Live, string? filterKey = null) =>
        PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = pipeline, BackfillModeType = backfill, FilterKey = filterKey,
            Context = new Dictionary<string, string> { ["reader"] = Guid.NewGuid().ToString("N") },
        })).Id;

    /// <summary>Pulls a subscription's page, waiting up to 5 s for <paramref name="expected"/> events.</summary>
    private static async Task<CursorPage<DeliveryEvent>> PullAsync(TagsHost host, Guid subscription, int expected = 0)
    {
        for (var attempt = 1; ; attempt++)
        {
            var page = PostHost.Value(await host.Delivery.PullAsync(subscription));

            if (page.Data.Count >= expected || attempt == 20)
                return page;

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }
    }

    private static IReadOnlyList<DeliveryEvent> Events(CursorPage<DeliveryEvent> page) => page.Data;

    private static Task<long> WorkAsync(TagsHost host, Guid postId, string kind) =>
        host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_work WHERE post_id=@post AND kind=@kind", ("post", postId), ("kind", kind));

    /// <summary>One OLX source in the test container: its pipelines are the sections.</summary>
    private sealed record Olx(TagsHost Host, Guid ContentSourceId)
    {
        internal async Task<Guid> PipelineAsync(string searchUrl) =>
            (await Host.Registry.DeclarePipelineAsync(new PipelineDeclaration
            {
                ContentSourceId = ContentSourceId, Scope = new PipelineScope { Url = searchUrl }, Name = "OLX · " + searchUrl[^20..],
            })).ValueOrThrow().Id;

        internal async Task<CaptureSaveResult> SaveAsync(Guid pipeline, string key, string title, string text)
        {
            var run = Guid.CreateVersion7(Host.Clock.GetUtcNow());
            await Host.ScalarAsync<long>("""
                WITH run AS (
                    INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,status,queued_at,started_at)
                    SELECT @run,id,'capture','manual',@now,'completed',@now,@now FROM scfd.pipelines WHERE id=@pipeline RETURNING 1)
                SELECT count(*) FROM run
                """, ("run", run), ("now", Host.Clock.GetUtcNow()), ("pipeline", pipeline));
            string url = $"https://www.olx.uz/d/obyavlenie/synthetic-{key}.html";
            var capture = new Capture
            {
                ExternalKey = key, Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = Host.Clock.GetUtcNow(),
                Body = Encoding.UTF8.GetBytes($"{title}\n{text}"), ContentProjection = $"{title}\n{text}", HttpStatus = 200, ContentType = "text/html",
            };
            var envelope = new PostEnvelope
            {
                Type = PostType.Listing, Title = title, Text = text, Language = new PostLanguage { Code = "uz" },
                Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
            };

            return (await Host.Posts.SaveCaptureAsync(ContentSourceId, run, capture, envelope)).ValueOrThrow();
        }
    }

    /// <summary>Stands in for <c>marketplace-listing-v1</c>: passes listings, asks for no tag-only revisions.</summary>
    private sealed class QuietListingFilter : IDeliveryPostFilter
    {
        internal const string FilterKey = "quiet-listing-v1";

        public string Key => FilterKey;

        public bool IsMatch(PostEnvelope envelope) => envelope.Type == PostType.Listing;

        public bool ShouldIgnoreTagOnlyUpdate => true;
    }

    /// <summary>Stands in for the OLX adapter: serves <c>olx.uz</c> and declares four sections.</summary>
    private sealed class OlxCatalog : ISourceAdapter, IContentSourceSectionCatalog
    {
        public string Key => "olx_uz_website";


        public bool CanServe(ContentSourceModel source) => source.PlatformInstanceType == PlatformInstanceType.Other && source.Url.IdnHost == "olx.uz";

        public AdapterDescriptor Describe(ContentSourceModel source) => new()
        {
            SourceUrl = "https://www.olx.uz/", HostKey = "www.olx.uz", Steps = [], Plans = new Dictionary<WorkType, IReadOnlyList<string>>(),
        };

        public IReadOnlyList<ContentSourceSectionDefinition> Sections(ContentSourceModel source) =>
        [
            Section("apartments-rent", ApartmentsUrl, new SectionImpliedTags("listing", "real-estate/apartments")),
            Section("houses-rent", HousesUrl, new SectionImpliedTags("listing", "real-estate/houses")),
            Section("other", OtherUrl, null),
            Section("ghost", GhostUrl, new SectionImpliedTags("listing", "real-estate/no-such-node")),
        ];

        private static ContentSourceSectionDefinition Section(string key, string url, SectionImpliedTags? implied) =>
            new(key, url, "und") { Key = key, IsRestrictedToPath = false, ShouldRegisterPassivePipeline = false, ImpliedTags = implied };
    }
}
