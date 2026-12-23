using System.Text;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Posts.Enums;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace Scfd.Tests.Integration.Posts;

[Collection("Post delivery transactions")]
public sealed class PostStoreTests
{
    [Fact]
    public async Task ReextractingASavedCapture_ShouldNotClaimANewAvailabilityCheck()
    {
        await using var host = await PostHost.StartAsync();
        var capture = Capture(host, "reextract", "An unchanged source snapshot.");
        host.Clock.Advance(TimeSpan.FromHours(1));
        var saved = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture,
            Envelope("Original extraction", capture.ContentProjection)));
        host.Clock.Advance(TimeSpan.FromHours(12));

        var replay = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { ContentProjection = "New parser projection of the same saved source bytes." },
            Envelope("Corrected extraction", "Complete source text")));

        replay.Post.Id.Should().Be(saved.Post.Id);
        replay.Post.Revision.Should().Be(2);
        replay.Post.Links.Single().CapturedAtUtc.Should().Be(capture.CapturedAtUtc);
        replay.Post.Links.Single().LastSeenAtUtc.Should().Be(capture.CapturedAtUtc);
        replay.Post.Links.Single().LastCheckedAtUtc.Should().BeNull();
        replay.Post.Links.Single().CheckCount.Should().Be(0);
        replay.Post.Links.Single().NextCheckEligibleAtUtc.Should().Be(capture.CapturedAtUtc.AddHours(6));
    }

    [Fact]
    public async Task Query_ShouldExposeAvailabilityEvidenceSeparatelyFromTheContentCapture()
    {
        await using var host = await PostHost.StartAsync();
        var capture = Capture(host, "checks", "A source post with immutable content.");
        var saved = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture,
            Envelope("Checks", capture.ContentProjection) with
            {
                Extras = new Dictionary<string, System.Text.Json.JsonElement>
                {
                    ["source"] = System.Text.Json.JsonSerializer.SerializeToElement(new { schema = "fixture.v1", fields = new { contentSourceOnly = true } }),
                },
            }));

        saved.Post.Links.Single().LastCheckedAtUtc.Should().BeNull();
        host.Clock.Advance(TimeSpan.FromHours(1));
        var observation = new LinkObservation
        {
            ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 304,
        };

        PostHost.Value(await host.Posts.ObserveLinkAsync(host.ContentSourceId, observation));
        var post = PostHost.Value(await host.Posts.GetPostAsync(saved.Post.Id));
        var link = post.Links.Single();

        link.CapturedAtUtc.Should().Be(capture.CapturedAtUtc);
        link.LastCheckedAtUtc.Should().Be(host.Clock.GetUtcNow());
        link.LastSeenAtUtc.Should().Be(host.Clock.GetUtcNow());
        link.NextCheckEligibleAtUtc.Should().Be(host.Clock.GetUtcNow().AddHours(6));
        link.LastCheckOutcomeType.Should().Be(LinkSignalType.Present);
        link.LastCheckHttpStatus.Should().Be(304);
        link.CheckCount.Should().Be(1);
        link.SourceFields!.Value.GetProperty("fields").GetProperty("contentSourceOnly").GetBoolean().Should().BeTrue();
        link.LastCheckRunId.Should().BeNull();
        post.Revision.Should().Be(1);
    }

    [Fact]
    public async Task SaveCapture_ShouldWriteOneCaptureAndEvent_WhenAClaimIsReplayed()
    {
        await using var host = await PostHost.StartAsync();
        var subscription = PostHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = host.PipelineId,
        }));
        var capture = Capture(host, "concert", "A live concert with enough descriptive text to distinguish this event from other events.");
        var envelope = Envelope("A concert", capture.ContentProjection);

        var first = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, envelope));
        host.Clock.Advance(TimeSpan.FromHours(1));
        var replay = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, envelope));

        first.IsUpdated.Should().BeTrue(); replay.IsUpdated.Should().BeFalse(); replay.CaptureId.Should().BeNull();
        replay.Post.Id.Should().Be(first.Post.Id); replay.Post.Revision.Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.captures")).Should().Be(1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.subscription_event")).Should().Be(1);
        (await host.ScalarAsync<byte[]>("SELECT body_inline FROM scfd.captures")).Should().Equal(capture.Body.ToArray());

        var page = await host.PullUntilAsync(subscription.Id, page => page.Data.Count == 1);

        page.Data.Should().ContainSingle(); page.Data[0].Revision.Should().Be(1);
    }

    [Fact]
    public async Task DifferentExternalUrls_ShouldStoreDirectDuplicateGroupsAndRefreshWhenAReadingChanges()
    {
        await using var host = await PostHost.StartAsync();
        const string text = "On March 5 at 16:30 Teplo hosts a masterclass on creating the atmosphere of a spring holiday.";
        const string newText = "The same studio will host a poetry evening on March 12 with a different host and a new program.";
        var primary = Capture(host, "class-original", text) with { OriginKey = "https://example.com/original" };
        var firstCopy = Capture(host, "class-copy-1", text) with { OriginKey = "https://example.com/copy1" };
        var secondCopy = Capture(host, "class-copy-2", text) with { OriginKey = "https://example.com/copy2" };

        var original = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            primary, Envelope("Masterclass", text)));
        var duplicate = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            firstCopy, Envelope("Masterclass", text)));
        var another = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            secondCopy, Envelope("Masterclass", text)));

        duplicate.Post.Links.Single().Duplicate.Should().Be(new PostDuplicateModel(original.LinkId,
            original.Post.Id, primary.Url, PostDuplicateMatchType.Exact, 1f) { ReferenceContentSourceId = host.ContentSourceId });
        another.Post.Links.Single().Duplicate.Should().Be(duplicate.Post.Links.Single().Duplicate);

        var edit = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            primary with { CapturedAtUtc = primary.CapturedAtUtc.AddMinutes(1), ContentProjection = newText },
            Envelope("Poetry evening", newText)));

        edit.Post.Links.Single().Duplicate.Should().BeNull();

        var reread = PostHost.Value(await host.Posts.GetPostAsync(duplicate.Post.Id));
        var secondReread = PostHost.Value(await host.Posts.GetPostAsync(another.Post.Id));
        var grouped = new[] { reread.Links.Single().Duplicate, secondReread.Links.Single().Duplicate };
        grouped.Count(item => item is not null && item.GroupId != original.LinkId).Should().Be(1);
    }

    /// <summary>Seeds posts that share a kind and nothing else, enough of them for the planner to weigh its indexes.</summary>
    private const string TwoThousandPosts = """
        SET session_replication_role = replica;
        INSERT INTO scfd.posts(id,kind,state_since,first_seen_at,last_updated_at,base)
        SELECT md5('post' || n)::uuid,'event',now(),now(),now(),'{}' FROM generate_series(1,2000) n;
        INSERT INTO scfd.post_links(id,content_source_id,post_id,external_key,url,url_key,origin_key,state_since,first_seen_at,last_updated_at,latest_content_hash)
        SELECT md5('link' || n)::uuid,gen_random_uuid(),md5('post' || n)::uuid,'link' || n,'https://example.com/' || n,decode(md5('url' || n),'hex'),
            'https://example.com/origin/' || n,now(),now(),now(),sha256(n::text::bytea) FROM generate_series(1,2000) n;
        INSERT INTO scfd.post_texts(post_id,locale,match_text,text_norm_hash,num_sig,updated_at)
        SELECT md5('post' || n)::uuid,'en','',decode(md5('text' || n),'hex'),decode(md5(''),'hex'),now() FROM generate_series(1,2000) n;
        INSERT INTO scfd.link_readings(link_id,capture_id,captured_at,extractor_version,contacts,updated_at)
        SELECT md5('link' || n)::uuid,gen_random_uuid(),now(),'1','[]',now() FROM generate_series(1,2000) n;
        ANALYZE scfd.posts, scfd.post_links, scfd.post_texts, scfd.link_readings;
        SELECT 1
        """;

    [Fact]
    public async Task DuplicateLookup_ShouldReadThroughIndexes()
    {
        await using var host = await PostHost.StartAsync();
        await host.ScalarAsync<int>(TwoThousandPosts);
        byte[] key = [1];

        string plan = await QueryPlan.ReadAsync(host.ConnectionString, PostgresPostRepository.DuplicateCandidatesSql,
            ("url", key), ("origin", "https://example.com/original"), ("kind", "event"), ("rich", true), ("hash", key),
            ("textRich", true), ("text", key), ("signature", key), ("contacts", "[]"));

        plan.Should().Contain("ix_post_links_url_key").And.Contain("ix_post_links_origin_key")
            .And.Contain("ix_links_duplicate_hash").And.Contain("ix_post_texts_norm_hash");
        plan.Should().NotContain("Seq Scan on post_links").And.NotContain("Seq Scan on post_texts");
    }

    [Fact]
    public async Task ListPosts_ShouldReadTheNewestInIndexOrder()
    {
        await using var host = await PostHost.StartAsync();

        string plan = await QueryPlan.ReadAsync(host.ConnectionString, PostgresPostRepository.RecentIdsSql, ("limit", 100));

        plan.Should().Contain("ix_posts_last_updated").And.NotContain("Sort");
    }

    [Fact]
    public async Task DuplicateFlag_ShouldRequireAnotherUrlAndCompatibleMedia()
    {
        await using var host = await PostHost.StartAsync();
        const string text = "The community gallery is showing ceramic works by local makers throughout the spring exhibition.";
        var post = Capture(host, "shared-caption", text) with { OriginKey = "https://example.com/post/one" };
        var reading = Envelope("Ceramic works", text) with
        {
            Media = [new() { Type = MediaType.Image, Url = "https://example.com/media/one.jpg" }],
        };
        var original = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, post, reading));
        var alias = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            post with { ExternalKey = "same-external-url" }, reading));

        alias.Post.Id.Should().Be(original.Post.Id);
        alias.Post.Links.Should().OnlyContain(link => link.Duplicate == null);

        var other = Capture(host, "second-media", text) with { OriginKey = "https://example.com/post/two" };
        var differentMedia = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, other,
            reading with { Media = [new() { Type = MediaType.Image, Url = "https://example.com/media/two.jpg" }] }));

        differentMedia.Post.Id.Should().NotBe(original.Post.Id);
        differentMedia.Post.Links.Single().Duplicate.Should().BeNull();
    }

    [Fact]
    public async Task SaveCapture_ShouldResolveFieldsByRecency_WhenOriginsIdentifyTheSamePost()
    {
        await using var host = await PostHost.StartAsync();
        var secondContentSource = await host.ContentSourceAsync("voyage.uz");
        var first = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            Capture(host, "event", "Original organizer event text") with { OriginKey = "https://organizer.example/event/42" }, Envelope("Original title", "Original body") with
            {
                FieldSources = new Dictionary<string, FieldSource>
                {
                    ["title"] = new() { TierLevel = ExtractionTierLevel.Rules, Rule = "lower-title" },
                    ["text"] = new() { TierLevel = ExtractionTierLevel.Rules, Rule = "lower-text" },
                },
            }));
        host.Clock.Advance(TimeSpan.FromHours(1));
        var second = PostHost.Value(await host.Posts.SaveCaptureAsync(secondContentSource, null,
            Capture(host, "listing", "Corrected organizer event text", "voyage.uz") with { OriginKey = "https://organizer.example/event/42" }, Envelope("Corrected title", "Corrected body") with
            {
                Text = null,
                FieldSources = new Dictionary<string, FieldSource> { ["title"] = new() { TierLevel = ExtractionTierLevel.Rules, Rule = "higher-title" } },
            }));

        second.Post.Id.Should().Be(first.Post.Id);
        second.Post.Links.Should().HaveCount(2);
        second.Post.Base.Title.Should().Be("Corrected title");
        second.Post.FieldSources["title"].Should().Be(second.LinkId);
        second.Post.FieldSources["text"].Should().Be(first.LinkId);
        second.Post.Base.Text.Should().Be("Original body");
        second.Post.Base.FieldSources["title"].Rule.Should().Be("higher-title");
        second.Post.Base.FieldSources["text"].Rule.Should().Be("lower-text");
        second.Post.Revision.Should().Be(2);
    }

    [Fact]
    public async Task SaveCapture_ShouldKeepStructuredEventsApart_WhenTheyShareAPageButHaveDistinctOrigins()
    {
        await using var host = await PostHost.StartAsync();
        var capture = Capture(host, "shared", "An event published on a shared calendar page with the same repeated template body.");
        var first = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { ExternalKey = "event-one", OriginKey = "urn:event:one" }, Envelope("Same title", capture.ContentProjection)));
        var second = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            capture with { ExternalKey = "event-two", OriginKey = "urn:event:two" }, Envelope("Same title", capture.ContentProjection)));

        second.Post.Id.Should().NotBe(first.Post.Id);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.posts")).Should().Be(2);
    }

    [Fact]
    public async Task SaveCapture_ShouldKeepEqualTextsApart_WhenTheirDatesOrContactsDiffer()
    {
        await using var host = await PostHost.StartAsync();
        const string text = "The community choir rehearses in the old library hall and welcomes new voices of any age.";
        async Task<Guid> SaveAsync(string key, string day, string phone) => PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            Capture(host, key, text), Envelope("Choir", text) with
            {
                Dates = [new() { RoleType = DateRoleType.Start, Value = day, PrecisionLevel = DatePrecisionLevel.Day }],
                Contacts = [new() { Type = ContactType.Phone, Value = phone }],
            })).Post.Id;

        var first = await SaveAsync("first", "2026-11-05", "+998901112233");
        var otherDate = await SaveAsync("other-date", "2026-11-12", "+998901112233");
        var otherPhone = await SaveAsync("other-phone", "2026-11-05", "+998909998877");
        var repost = await SaveAsync("repost", "2026-11-05", "+998901112233");

        otherDate.Should().NotBe(first, "the text announces another date");
        otherPhone.Should().NotBe(first, "the text names another contact");
        repost.Should().Be(first);
    }

    [Fact]
    public async Task Observe_ShouldRequireAnother404AndRestoreGonePosts_WhenCheckedAgain()
    {
        await using var host = await PostHost.StartAsync();
        var capture = Capture(host, "deleted", "The event that disappears.");
        var original = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture, Envelope("Delete me", capture.ContentProjection)));
        var missing = new LinkObservation { ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_404", HttpStatus = 404 };

        var suspect = PostHost.Value(await host.Posts.ObserveLinkAsync(host.ContentSourceId, missing));

        suspect.Status.Should().Be(PostStatus.Suspect);
        host.Clock.Advance(TimeSpan.FromHours(6));
        var gone = PostHost.Value(await host.Posts.ObserveLinkAsync(host.ContentSourceId, missing));

        gone.Status.Should().Be(PostStatus.Gone);
        host.Clock.Advance(TimeSpan.FromHours(6));
        var restored = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, Envelope("Delete me", capture.ContentProjection)));

        restored.IsUpdated.Should().BeFalse(); restored.Post.Id.Should().Be(original.Post.Id);
        restored.Post.Status.Should().Be(PostStatus.Live); restored.Post.Links[0].Status.Should().Be(LinkStatus.Relisted);
    }

    [Fact]
    public async Task Observe_ShouldAbstainFromRollup_WhenContentSourceDeclaresNoCheckSchedule()
    {
        await using var host = await PostHost.StartAsync();
        var source = await host.ContentSourceAsync("feed.example");
        var capture = Capture(host, "item", "A feed entry", "feed.example");
        PostHost.Value(await host.Posts.SaveCaptureAsync(source, null, capture, Envelope("Feed", capture.ContentProjection)));
        var post = PostHost.Value(await host.Posts.ObserveLinkAsync(source,
            new LinkObservation { ExternalKey = capture.ExternalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410 }));

        post.Status.Should().Be(PostStatus.Live); post.Links[0].Status.Should().Be(LinkStatus.Live);
    }

    [Fact]
    public async Task Unmerge_ShouldRestoreOriginalLinksAndPreventAutomaticMerge_WhenTheMergeWasWrong()
    {
        await using var host = await PostHost.StartAsync();
        var first = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            Capture(host, "one", "First event"), Envelope("First", "First event")));
        var second = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            Capture(host, "two", "Second event"), Envelope("Second", "Second event")));
        var merge = PostHost.Value(await host.Posts.MergeAsync(first.Post.Id, second.Post.Id));

        PostHost.Value(await host.Posts.GetPostAsync(first.Post.Id)).Links.Should().HaveCount(2);

        PostHost.Value(await host.Posts.UnmergeAsync(merge.Id)).IsUndone.Should().BeTrue();
        PostHost.Value(await host.Posts.GetPostAsync(first.Post.Id)).Links.Should().ContainSingle();
        PostHost.Value(await host.Posts.GetPostAsync(second.Post.Id)).Links.Should().ContainSingle();

        var changed = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null,
            Capture(host, "two", "First event"), Envelope("First", "First event")));

        changed.Post.Id.Should().Be(second.Post.Id);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_keep_apart")).Should().Be(1);
    }

    [Fact]
    public async Task Unmerge_ShouldDropTheTextOfTheLinkThatLeft()
    {
        const string Locales = "SELECT string_agg(locale,',' ORDER BY locale) FROM scfd.post_texts WHERE post_id=@post";
        await using var host = await PostHost.StartAsync();
        var english = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, Capture(host, "en", "A concert"), Envelope("Concert", "A concert")));
        host.Clock.Advance(TimeSpan.FromHours(1));
        var russian = PostHost.Value(await host.Posts.SaveCaptureAsync(host.ContentSourceId, null, Capture(host, "ru", "Концерт"),
            Envelope("Концерт", "Концерт") with { Language = new PostLanguage { Code = "ru" } }));
        var merge = PostHost.Value(await host.Posts.MergeAsync(english.Post.Id, russian.Post.Id));
        (await host.ScalarAsync<string>(Locales, ("post", english.Post.Id))).Should().Be("en,ru");

        PostHost.Value(await host.Posts.UnmergeAsync(merge.Id));

        (await host.ScalarAsync<string>(Locales, ("post", english.Post.Id))).Should().Be("en", "the Russian link is on its own post again");
        (await host.ScalarAsync<string>(Locales, ("post", russian.Post.Id))).Should().Be("ru");
    }

    [Fact]
    public async Task ListPosts_ShouldReturnEachPostAsItsSingleReadDoes_NewestChangedFirst_WhenPostsHaveSeveralLinks()
    {
        await using var host = await PostHost.StartAsync();
        var voyage = await host.ContentSourceAsync("voyage.uz");
        var afisha = await host.ContentSourceAsync("afisha.uz");
        var ids = new List<Guid>();
        foreach (var name in new[] { "alpha", "beta", "gamma" })
        {
            var text = $"The {name} evening has its own programme, its own hosts and a hall booked for it alone.";
            var post = Guid.Empty;
            foreach (var (source, domain) in new[] { (host.ContentSourceId, "mstar.uz"), (voyage, "voyage.uz"), (afisha, "afisha.uz") })
            {
                host.Clock.Advance(TimeSpan.FromMinutes(1));
                var envelope = source == voyage
                    ? Envelope(name, text) with
                    {
                        Extras = new Dictionary<string, System.Text.Json.JsonElement>
                        {
                            ["source"] = System.Text.Json.JsonSerializer.SerializeToElement(new { schema = "fixture.v1", fields = new { name } }),
                        },
                    }
                    : Envelope(name, text);
                post = PostHost.Value(await host.Posts.SaveCaptureAsync(source, null,
                    Capture(host, name, text, domain) with { OriginKey = $"https://organizer.example/{name}" }, envelope)).Post.Id;
            }
            if (name == "alpha")
                PostHost.Value(await host.Posts.ObserveLinkAsync(host.ContentSourceId,
                    new LinkObservation { ExternalKey = name, SignalType = LinkSignalType.Present, Reason = "seen_again", HttpStatus = 304 }));
            ids.Add(post);
        }

        var listed = PostHost.Value(await host.Posts.ListPostsAsync());
        var single = new List<PostModel>();
        foreach (var id in ids.AsEnumerable().Reverse())
            single.Add(PostHost.Value(await host.Posts.GetPostAsync(id)));

        listed.Select(post => post.Id).Should().Equal(ids[2], ids[1], ids[0]);
        listed.Should().OnlyContain(post => post.Links.Count == 3);
        listed[2].Links.Single(link => link.ContentSourceId == host.ContentSourceId).CheckCount.Should().Be(1);
        System.Text.Json.JsonSerializer.Serialize(listed, WoD.Sdk.Beta.Be.Foundation.Serialization.JsonOptionsConstants.Default)
            .Should().Be(System.Text.Json.JsonSerializer.Serialize(single, WoD.Sdk.Beta.Be.Foundation.Serialization.JsonOptionsConstants.Default),
                "the list reads each post, its links and their order as the single read does");
        PostHost.Value(await host.Posts.ListPostsAsync(limit: 2)).Select(post => post.Id).Should().Equal(ids[2], ids[1]);
    }

    internal static Capture Capture(PostHost host, string key, string text, string domain = "mstar.uz") => new()
    {
        ExternalKey = key, Url = $"https://{domain}/{key}", RequestUrl = $"https://{domain}/{key}", FinalUrl = $"https://{domain}/{key}",
        CapturedAtUtc = host.Clock.GetUtcNow(), Body = Encoding.UTF8.GetBytes(text), ContentProjection = text, HttpStatus = 200, ContentType = "text/html",
    };

    internal static PostEnvelope Envelope(string title, string text) => new()
    {
        Type = PostType.Event, Title = title, Text = text, Language = new PostLanguage { Code = "en" },
        Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
    };
}
