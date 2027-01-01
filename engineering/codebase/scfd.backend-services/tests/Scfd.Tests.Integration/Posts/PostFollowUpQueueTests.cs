using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Scfd.Tests.Integration.PostExtraction;
using Scfd.Tests.Integration.Subjects;
using Scfd.Tests.Integration.Tagging;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Reprocessing;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;

namespace Scfd.Tests.Integration.Posts;

/// <summary>What a saved post queues when its price, text or tags change, so the subject follows the post.</summary>
public sealed class PostFollowUpQueueTests
{
    private const string Plain = "Two-room flat, furnished.";
    private const string Week = "Moda haftaligi 12-14 dekabr kunlari Uzexpocentre'da bo'ladi.";
    private const string Closed = "The gallery is closed today.";

    [Fact]
    public async Task PriceOnlyChange_ShouldQueueTheListingExtraction_AndGiveTheSubjectTheNewPrice()
    {
        await using var host = await StartAsync();
        var post = await SaveAsync(host, Plain, 500m);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: "listing", domains: [new { node = "real-estate/apartments", primary = true }])),
            ScriptedAiModelCaller.Answer(SubjectsHost.Listing(500m)));
        await DrainAsync(host);
        (await OfferAsync(host, post)).Should().StartWith("500");

        await SaveAsync(host, host.Posts, Plain, 500m, page: "The same ad after a view.");
        (await QueueAsync(host)).Should().Be("none", "a page that changed around the same fields queues nothing");

        await SaveAsync(host, Plain, 450m);
        (await QueueAsync(host)).Should().Be("extract-listing");
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(SubjectsHost.Listing(450m)));
        await DrainAsync(host);

        (await OfferAsync(host, post)).Should().StartWith("450");
        (await QueueAsync(host)).Should().Be("none");
        host.Caller.Requests.Should().HaveCount(3, "the tags do not depend on the price");
    }

    [Fact]
    public async Task PriceOnlyChange_ShouldSurviveTheExtractionThatReadTheOldPrice()
    {
        await using var host = await StartAsync();
        var post = await SaveAsync(host, Plain, 500m);
        await host.ExtractAsync(post, "extract-listing", SubjectsHost.Listing(500m), "real-estate/apartments");
        await host.ExecuteAsync("DELETE FROM scfd.post_work");
        await SaveAsync(host, Plain, 480m);
        await using var other = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        host.Caller.Respond = _ =>
        {
            host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(SubjectsHost.Listing(450m));
            SaveAsync(host, other.ServiceProvider.GetRequiredService<IPostBroker>(), Plain, 450m, page: Plain).GetAwaiter().GetResult();
            return ScriptedAiModelCaller.Answer(SubjectsHost.Listing(480m));
        };

        (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);
        (await QueueAsync(host)).Should().Be("extract-listing,subject-resolve");
        await DrainAsync(host);

        (await OfferAsync(host, post)).Should().StartWith("450");
    }

    [Fact]
    public async Task PriceOnlyChange_ShouldAskAgain_WhenTheListingHadItsLastInvalidAnswer()
    {
        await using var host = await StartAsync();
        var post = await SaveAsync(host, Plain, 500m);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: "listing", domains: [new { node = "real-estate/apartments", primary = true }])));
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer("{}");
        for (int day = 0; day < 10; day++)
        {
            await DrainAsync(host);
            host.Clock.Advance(TimeSpan.FromDays(1.1));
        }
        host.Caller.Requests.Should().HaveCount(4, "one tagging call and three extraction calls");
        (await QueueAsync(host)).Should().Be("none");

        await SaveAsync(host, Plain, 450m);
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(SubjectsHost.Listing(450m));
        await DrainAsync(host);

        (await OfferAsync(host, post)).Should().StartWith("450");
        host.Caller.Requests.Should().HaveCount(5);
    }

    [Fact]
    public async Task PriceOnlyChange_ShouldNotPayAgainForAPrice_WhenItGoesBackAndForthBetweenTwo()
    {
        await using var host = await StartAsync();
        await SaveAsync(host, Plain, 500m);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: "listing", domains: [new { node = "real-estate/apartments", primary = true }])));
        host.Caller.Respond = _ => ScriptedAiModelCaller.Answer("{}");
        await DrainAsync(host);

        for (int turn = 0; turn < 5; turn++)
            foreach (decimal price in new[] { 450m, 500m })
            {
                await SaveAsync(host, Plain, price);
                await DrainAsync(host);
            }

        host.Caller.Requests.Should().HaveCount(7, "one tagging call, and three extraction calls per price");
    }

    [Fact]
    public async Task TextChangedBack_ShouldQueueTheSubjectResolution()
    {
        await using var host = await StartAsync();
        var post = await ResolvedTwiceAsync(host, "Flat for 500 USD.", "Flat for 450 USD.");

        await SaveAsync(host, "Flat for 500 USD.", 500m);

        (await QueueAsync(host)).Should().Be("subject-resolve", "the first text has its tags and its extraction");
        await DrainAsync(host);
        (await OfferAsync(host, post)).Should().StartWith("500");
        host.Caller.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task TextChangedBack_ShouldQueueTheListingExtraction_WhenThePriceMovedSinceItsAnswer()
    {
        await using var host = await StartAsync();
        var post = await ResolvedTwiceAsync(host, Plain, "Two-room flat, furnished, cheaper now.");

        await SaveAsync(host, Plain, 450m);

        (await QueueAsync(host)).Should().Be("extract-listing", "the first text's answer states the old price");
        (await OfferAsync(host, post)).Should().StartWith("450");
    }

    [Fact]
    public async Task TextChanged_ShouldKeepTheEvent_WhileTheNewTextHasNoDoneTags()
    {
        await using var host = await StartEventsAsync();
        var post = await BoundAsync(host);

        await RewriteAsync(host, "Gallery", Closed);
        (await EventAsync(host, post)).Should().Be("bound:2026-12-12", "the tags are pending");

        host.Caller.Enqueue(ScriptedAiModelCaller.Error(AiErrorKind.Unavailable));
        await DrainAsync(host);
        (await EventAsync(host, post)).Should().Be("bound:2026-12-12", "the tags failed and are asked for again");
    }

    [Fact]
    public async Task TextChanged_ShouldTakeThePostOffItsEvent_WhenTheNewTagsNameNeitherEventNorListing()
    {
        await using var host = await StartEventsAsync();
        var post = await BoundAsync(host);
        await RewriteAsync(host, "Gallery", Closed);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: "none")));

        await DrainAsync(host);
        (await EventAsync(host, post)).Should().Be("free:none", "no live post states the run");

        await RewriteAsync(host, "Fashion week", Week);
        await DrainAsync(host);
        (await EventAsync(host, post)).Should().Be("bound:2026-12-12", "the first text has its tags and its answer");

        await RewriteAsync(host, "Gallery", Closed);
        await DrainAsync(host);
        (await EventAsync(host, post)).Should().Be("free:none", "the second text has its tags");
        host.Caller.Requests.Should().HaveCount(3);
        (await QueueAsync(host)).Should().Be("none");
    }

    [Fact]
    public async Task TextChanged_ShouldTakeThePostOffItsEvent_WhenItBecameAListingNobodyWants()
    {
        await using var host = await StartEventsAsync();
        var post = await BoundAsync(host);
        await RewriteAsync(host, "Flat", Plain);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: "listing", domains: [new { node = "real-estate/apartments", primary = true }])));

        await DrainAsync(host);

        (await EventAsync(host, post)).Should().Be("free:none");
        (await QueueAsync(host)).Should().Be("none");
        host.Caller.Requests.Should().HaveCount(3, "nobody asks for the listing's answer");
    }

    [Fact]
    public async Task TextChanged_ShouldTakeThePostOffItsListing_WhenTheNewTagsNameNeitherEventNorListing()
    {
        await using var host = await StartAsync();
        var post = await SaveAsync(host, Plain, 500m);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: "listing", domains: [new { node = "real-estate/apartments", primary = true }])),
            ScriptedAiModelCaller.Answer(SubjectsHost.Listing(500m)), ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: "none")));
        await DrainAsync(host);
        (await OfferAsync(host, post)).Should().StartWith("500");

        await SaveAsync(host, Closed, 500m);
        await DrainAsync(host);

        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subject_relations")).Should().Be(0);
        (await host.ScalarAsync<string>("SELECT facts->>'priceSpread' FROM scfd.subjects")).Should().Be("[]");
        (await QueueAsync(host)).Should().Be("none");
    }

    [Theory]
    [InlineData("none")]
    [InlineData("listing")]
    public async Task TextChanged_ShouldCloseTheFlagOfThePost_WhenTheNewTagsNameNoEvent(string subjectType)
    {
        await using var host = await StartEventsAsync();
        var saved = await host.SaveAsync("fw", "Fashion week", Week);
        await host.ExtractAsync(saved.Post.Id, "extract-event", SubjectsHost.Event(" "), "style-fashion");
        (await host.Subjects().ResolveAsync(saved.Post.Id)).ValueOrThrow().Outcomes.Single().Reason.Should().Be("no-name");
        await host.ExecuteAsync("DELETE FROM scfd.post_work");
        await RewriteAsync(host, "Gallery", Closed);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: subjectType)));

        await DrainAsync(host);

        (await host.Subjects().ReportAsync()).ValueOrThrow().Flags.Should().BeEmpty();
        (await QueueAsync(host)).Should().Be("none");
    }

    [Theory]
    [InlineData("none")]
    [InlineData("listing")]
    public async Task Rerun_ShouldTakeThePostOffItsEvent_WhenTheSameTextIsNoEventAnyMore(string subjectType)
    {
        await using var host = await StartEventsAsync();
        var post = await BoundAsync(host);
        (await host.Scoped.GetRequiredService<IPromptsBroker>().SavePromptAsync(new PromptDraft
        {
            UseCase = PostTagsConstants.UseCase, SystemTemplate = TagsHost.SystemTemplate, UserTemplate = $"New.\n{TagsHost.UserTemplate}", By = "test",
        })).ValueOrThrow();
        var run = (await host.Scoped.GetRequiredService<IPostReprocessingBroker>().RerunAsync(new PostRerunRequest
        {
            PostIds = [post], UseCases = [PostTagsConstants.UseCase],
        })).ValueOrThrow();
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: subjectType)));

        await DrainAsync(host);

        (await EventAsync(host, post)).Should().Be("free:none");
        (await host.Scoped.GetRequiredService<IPostReprocessingBroker>().GetRunAsync(run.RunId!.Value)).ValueOrThrow().IsDone.Should().BeTrue();
    }

    private static Task<TagsHost> StartEventsAsync()
    {
        return PostExtractionTests.StartAsync(true, services =>
        {
            services.AddScfdSubjects().Configure(options => options.Enabled = true);
            services.AddScfdPostReprocessing();
        }, PostExtractionTests.Want("event", "style-fashion"));
    }

    /// <summary>Saves the week's announcement and lets the three passes bind it.</summary>
    private static async Task<Guid> BoundAsync(TagsHost host)
    {
        var saved = await host.SaveAsync("fw", "Fashion week", Week);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer()), ScriptedAiModelCaller.Answer(PostExtractionTests.EventAnswer()));
        await DrainAsync(host);
        (await EventAsync(host, saved.Post.Id)).Should().Be("bound:2026-12-12");

        return saved.Post.Id;
    }

    private static Task<CaptureSaveResult> RewriteAsync(
        TagsHost host,
        string title,
        string text)
    {
        host.Clock.Advance(TimeSpan.FromHours(1));

        return host.SaveAsync("fw", title, text);
    }

    /// <summary>Reads <c>bound</c> or <c>free</c> for the post, then the starts of the event's runs.</summary>
    private static Task<string> EventAsync(TagsHost host, Guid postId)
    {
        return host.ScalarAsync<string>("""
            SELECT CASE WHEN EXISTS (SELECT FROM scfd.subject_relations WHERE post_id=@post) THEN 'bound:' ELSE 'free:' END
                || COALESCE((SELECT string_agg(starts::text, ',' ORDER BY starts) FROM scfd.subject_occurrences WHERE NOT is_predicted), 'none')
            """, ("post", postId));
    }

    /// <summary>Saves, extracts and resolves a flat at 500 USD under one text, then at 450 USD under another.</summary>
    private static async Task<Guid> ResolvedTwiceAsync(
        TagsHost host,
        string first,
        string second)
    {
        var post = Guid.Empty;
        foreach (var (text, price) in new[] { (first, 500m), (second, 450m) })
        {
            post = await SaveAsync(host, text, price);
            await host.ExtractAsync(post, "extract-listing", SubjectsHost.Listing(price), "real-estate/apartments");
            (await host.Subjects().ResolveAsync(post)).ValueOrThrow();
        }
        await host.ExecuteAsync("DELETE FROM scfd.post_work");

        return post;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reprice_ShouldReachTheSubscriber_WhenItLandsWhileTheOldPriceIsExtracted(bool isDirectCall)
    {
        await using var host = await StartAsync();
        var subscription = await FollowAsync(host);
        var post = await TaggedFlatAsync(host);
        await using var other = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        host.Caller.Respond = _ =>
        {
            host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(SubjectsHost.Listing(450m));
            RepriceAsync(host, other.ServiceProvider).GetAwaiter().GetResult();

            return ScriptedAiModelCaller.Answer(SubjectsHost.Listing(500m));
        };

        if (isDirectCall)
            (await PostExtractionTests.Extraction(host).RunAsync(post)).ValueOrThrow().IsStored.Should().BeTrue();
        else
            (await PostExtractionTests.Extraction(host).ProcessDueAsync()).Should().Be(1);

        (await QueueAsync(host)).Should().Contain("extract-listing", "the price moved after the row's text was read");
        await DrainAsync(host);
        (await AnsweredPricesAsync(host, subscription, atLeast: 2)).Should().Equal(500m, 450m);
    }

    [Fact]
    public async Task DirectCall_ShouldStoreAndQueueNothing_WhenAWorkerAnsweredANewerRevisionMeanwhile()
    {
        await using var host = await StartAsync();
        var subscription = await FollowAsync(host);
        var post = await TaggedFlatAsync(host);
        await using var other = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        host.Caller.Respond = _ =>
        {
            host.Caller.Respond = _ => ScriptedAiModelCaller.Answer(SubjectsHost.Listing(450m));
            RepriceAsync(host, other.ServiceProvider).GetAwaiter().GetResult();
            other.ServiceProvider.GetRequiredService<IPostExtractionBroker>().ProcessDueAsync().GetAwaiter().GetResult();
            other.ServiceProvider.GetRequiredService<ISubjectBroker>().ProcessDueAsync().GetAwaiter().GetResult();

            return ScriptedAiModelCaller.Answer(SubjectsHost.Listing(500m));
        };

        (await PostExtractionTests.Extraction(host).RunAsync(post)).ValueOrThrow().IsStored.Should().BeFalse();

        (await host.ScalarAsync<string>("SELECT answer->'price'->>'amount' FROM scfd.post_extractions WHERE post_id=@post", ("post", post)))
            .Should().StartWith("450");
        (await QueueAsync(host)).Should().Be("none", "an answer that was not stored queues no subject");
        (await AnsweredPricesAsync(host, subscription, atLeast: 1)).Should().Equal(450m);
    }

    [Fact]
    public async Task DirectCall_ShouldLeaveARowQueuedSinceItReadThePost_WhenItsAnswerFails()
    {
        await using var host = await StartAsync();
        var post = await TaggedFlatAsync(host);
        await using var other = host.Scoped.GetRequiredService<IServiceScopeFactory>().CreateAsyncScope();
        host.Caller.Respond = _ =>
        {
            RepriceAsync(host, other.ServiceProvider).GetAwaiter().GetResult();

            return ScriptedAiModelCaller.Error(AiErrorKind.Timeout);
        };

        (await PostExtractionTests.Extraction(host).RunAsync(post)).ValueOrThrow();

        (await PostTagsQueueTests.RowAsync(host, post, "extract-listing")).Should().Be("0:-:free:due");
    }

    private static async Task<Guid> FollowAsync(TagsHost host)
    {
        return (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId,
        })).ValueOrThrow().Id;
    }

    /// <summary>Saves a flat at 500 USD and tags it, so its listing extraction waits in the queue.</summary>
    private static async Task<Guid> TaggedFlatAsync(TagsHost host)
    {
        var post = await SaveAsync(host, Plain, 500m);
        host.Caller.Enqueue(ScriptedAiModelCaller.Answer(TagsHost.Answer(subjectType: "listing", domains: [new { node = "real-estate/apartments", primary = true }])));
        await host.Tags.ProcessDueAsync();
        (await QueueAsync(host)).Should().Be("extract-listing");

        return post;
    }

    /// <summary>Saves the flat at 450 USD through another scope's broker, a minute on.</summary>
    private static Task<Guid> RepriceAsync(TagsHost host, IServiceProvider scope)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));

        return SaveAsync(host, scope.GetRequiredService<IPostBroker>(), Plain, 450m, page: Plain);
    }

    /// <summary>Reads the price each answer in the log states, once it holds that many answers.</summary>
    private static async Task<IEnumerable<decimal>> AnsweredPricesAsync(
        TagsHost host,
        Guid subscription,
        int atLeast)
    {
        return (await host.Delivery.PullUntilAsync(subscription, page => page.Data.Count(item => item.Type == DeliveryEventType.PostExtracted) >= atLeast, null, 100))
            .Data.Where(item => item.Type == DeliveryEventType.PostExtracted)
            .Select(item => item.Data!.Value.GetProperty("base").GetProperty("extras").GetProperty(ListingAiExtras.Key)
                .GetProperty("answer").GetProperty("price").GetProperty("amount").GetDecimal());
    }

    private static Task<TagsHost> StartAsync()
    {
        return PostExtractionTests.StartAsync(true,
            services => services.AddScfdSubjects().Configure(options => options.Enabled = true), PostExtractionTests.Want("listing", "real-estate"));
    }

    private static Task<Guid> SaveAsync(
        TagsHost host,
        string text,
        decimal price)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));

        return SaveAsync(host, host.Posts, text, price, page: text);
    }

    /// <summary>Saves the ad through a broker, now; <paramref name="page"/> is the page around its fields.</summary>
    private static async Task<Guid> SaveAsync(
        TagsHost host,
        IPostBroker posts,
        string text,
        decimal price,
        string page)
    {
        var capture = new Capture
        {
            ExternalKey = "ad", Url = "https://mstar.uz/ad", RequestUrl = "https://mstar.uz/ad", FinalUrl = "https://mstar.uz/ad",
            CapturedAtUtc = host.Clock.GetUtcNow(), Body = "x"u8.ToArray(), ContentProjection = $"{page} {price}", HttpStatus = 200,
            ContentType = "text/html",
        };

        return (await posts.SaveCaptureAsync(host.ContentSourceId, null, capture, PostStoreTests.Envelope("Flat", text) with
        {
            Type = PostType.Listing, Prices = [new() { Amount = price, Currency = "USD", RoleType = PriceRoleType.Listed }],
        })).ValueOrThrow().Post.Id;
    }

    private static async Task DrainAsync(TagsHost host)
    {
        await host.Tags.ProcessDueAsync();
        await PostExtractionTests.Extraction(host).ProcessDueAsync();
        await host.Subjects().ProcessDueAsync();
    }

    private static Task<string> QueueAsync(TagsHost host)
    {
        return host.ScalarAsync<string>(
            "SELECT COALESCE(string_agg(kind,',' ORDER BY kind),'none') FROM scfd.post_work");
    }

    private static Task<string> OfferAsync(TagsHost host, Guid postId)
    {
        return host.ScalarAsync<string>("SELECT offer->'price'->>'amount' FROM scfd.subject_relations WHERE post_id=@post", ("post", postId));
    }
}
