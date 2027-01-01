using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;

namespace Scfd.Tests.Integration.Sources;

/// <summary>The Sources reads over PostgreSQL: one source with two sections, every overview field asserted.</summary>
public sealed class ContentSourceOverviewStoreTests
{
    private const string Handle = "www.afisha.uz";
    private static readonly DateTimeOffset DayOne = new(2026, 11, 9, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetAllOverviews_ShouldDescribeEveryField_WhenTheContentSourceHasCollected()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host, name: "Afisha.uz", publisher: "afisha");
        var publisherId = await host.Registry.Declarer().PublisherIdAsync("afisha");
        var fashion = await FashionAsync(host, source);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var theatre = (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source, Name = "Afisha · Theatre", Scope = new PipelineScope { Url = $"https://{Handle}/ru/theatre" },
            Schedules = [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromDays(1) }],
        })).ValueOrThrow();

        // Day one: a capture run that stopped at its page limit captures two posts.
        var capture = await RunAsync(host, fashion.Id, "capture", "partial", "page_limit", 4, 23, DayOne, DayOne.AddMinutes(5));
        host.Clock.Advance(TimeSpan.FromMinutes(3));
        (await host.Posts.SaveCaptureAsync(source, capture, host.Capture(Handle, "concert", "A concert"),
            ContentSourceHost.Envelope("Concert", "A concert"))).ValueOrThrow();
        (await host.Posts.SaveCaptureAsync(source, capture, host.Capture(Handle, "expo", "An expo"),
            ContentSourceHost.Envelope("Expo", "An expo"))).ValueOrThrow();

        // Day two: a post with no run, a challenged check run, a subscriber, the operator's pace and a paused lane.
        host.Clock.Advance(new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero) - host.Clock.GetUtcNow());
        var now = host.Clock.GetUtcNow();
        (await host.Posts.SaveCaptureAsync(source, null, host.Capture(Handle, "lecture", "A lecture"),
            ContentSourceHost.Envelope("Lecture", "A lecture"))).ValueOrThrow();
        var check = await RunAsync(host, theatre.Id, "check", "partial", "source_outcome", 0, 0, now.AddMinutes(-50), now.AddMinutes(-49),
            "challenge", "captcha wall");
        (await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = fashion.Id, BackfillModeType = BackfillModeType.None,
        })).ValueOrThrow();
        var due = now.AddHours(2);
        await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@due WHERE pipeline_id=@pipeline", ("due", due), ("pipeline", fashion.Id));
        await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@due WHERE pipeline_id=@pipeline", ("due", now.AddHours(1)), ("pipeline", theatre.Id));
        (await host.Runs.SetReadingPaceAsync(source, 5000)).ValueOrThrow();
        await host.ExecuteAsync("""
            INSERT INTO scfd.host_lane(host_key,lane,consecutive_failures,last_challenge_type,paused_until)
            VALUES(@host,'default',3,'captcha',@until)
            """, ("host", Handle), ("until", now.AddMinutes(30)));

        var overview = (await host.Overview.GetAllOverviewsAsync()).ValueOrThrow().Should().ContainSingle().Subject;

        overview.Should().Match<ContentSourceOverviewModel>(value => value.ContentSourceId == source && value.Name == "Afisha.uz" && value.PlatformInstanceType == PlatformInstanceType.Other
            && value.Url.IdnHost == Handle && value.ContentPublisherId == publisherId && value.Status == ContentSourceCollectionStatus.NeedsAttention && value.NextPostFollowUpCaptureAt == due);
        overview.LastPostFollowUpCapture.Should().BeEquivalentTo(new ContentSourcePostFollowUpCaptureModel
        {
            RunId = capture, PipelineId = fashion.Id, At = DayOne.AddMinutes(5), Status = RunStatus.Partial, ReasonType = RunReasonType.PageLimit, NewPosts = 4, Found = 23,
        });
        overview.LastSuccessfulPostFollowUpCapture.Should().BeEquivalentTo(overview.LastPostFollowUpCapture, "a partial run still stored posts");
        overview.NewPostsDaily.Should().Equal(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 1);
        overview.Sections.Select(section => section.PipelineId).Should().Equal(fashion.Id, theatre.Id);
        overview.Sections[0].Should().BeEquivalentTo(new ContentSourceSectionModel
        {
            PipelineId = fashion.Id, Name = "Afisha · Ocharo", Url = $"https://{Handle}/ru/fashion", IsCollecting = true, IsPaused = false,
            PostFollowUpCaptureType = WorkType.Capture, NextWorkType = WorkType.Capture,
            CaptureEvery = TimeSpan.FromHours(6), CheckEvery = TimeSpan.FromDays(1), MaxPages = 5,
            LastRun = new ContentSourceSectionRunModel
            {
                RunId = capture, Type = WorkType.Capture, At = DayOne.AddMinutes(5), Status = RunStatus.Partial, ReasonType = RunReasonType.PageLimit, NewPosts = 4, Found = 23,
            },
            NextDueAt = due, Posts = 2, Subscribers = 1,
        });
        overview.Sections[1].Should().BeEquivalentTo(new ContentSourceSectionModel
        {
            PipelineId = theatre.Id, Name = "Afisha · Theatre", Url = $"https://{Handle}/ru/theatre", IsCollecting = false, IsPaused = false,
            CaptureEvery = null, CheckEvery = TimeSpan.FromDays(1), MaxPages = null,
            LastRun = new ContentSourceSectionRunModel
            {
                RunId = check, Type = WorkType.Check, At = now.AddMinutes(-49), Status = RunStatus.Partial, ReasonType = RunReasonType.SourceOutcome, NewPosts = 0, Found = 0,
            },
            NextDueAt = null, Posts = 0, Subscribers = 0,
        });
        overview.Health.Should().BeEquivalentTo(new ContentSourceHealthModel
        {
            HostKey = Handle, MinDelayMs = 5000, PausedUntil = now.AddMinutes(30), PauseReasonType = FetchOutcomeType.Challenge, ConsecutiveFailures = 3,
            LastRefusal = new ContentSourceRefusalModel { At = now.AddMinutes(-49), OutcomeType = FetchOutcomeType.Challenge, Message = "captcha wall" },
        });

        await host.ExecuteAsync("UPDATE scfd.host_lane SET paused_until=NULL,consecutive_failures=0 WHERE host_key=@host", ("host", Handle));

        (await host.Overview.GetAllOverviewsAsync()).ValueOrThrow()[0].Status.Should().Be(ContentSourceCollectionStatus.Healthy);

        await RunAsync(host, theatre.Id, "check", "queued", null, 0, 0, now, null);

        (await host.Overview.GetAllOverviewsAsync()).ValueOrThrow()[0].Status.Should().Be(ContentSourceCollectionStatus.Collecting);

        await host.ExecuteAsync("UPDATE scfd.host_lane SET paused_until=@until WHERE host_key=@host",
            ("until", now.AddMinutes(30)), ("host", Handle));

        (await host.Overview.GetAllOverviewsAsync()).ValueOrThrow()[0].Status.Should().Be(ContentSourceCollectionStatus.NeedsAttention);
    }

    [Fact]
    public async Task Health_ShouldShowAPause_WhenOnlyARetryAfterHoldsTheHost()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        await FashionAsync(host, source);
        // The pace write creates the host's row.
        (await host.Runs.SetReadingPaceAsync(source, 5000)).ValueOrThrow();
        var until = DayOne.AddHours(1);
        await host.ExecuteAsync("UPDATE scfd.host_state SET retry_after_until=@until WHERE host_key=@host", ("until", until), ("host", Handle));

        var overview = (await host.Overview.GetAllOverviewsAsync()).ValueOrThrow().Should().ContainSingle().Subject;
        var summary = (await host.Overview.GetSummaryAsync(source)).ValueOrThrow();
        var paced = (await host.Runs.SetReadingPaceAsync(source, 5000)).ValueOrThrow();

        (overview.Health.PausedUntil, overview.Status).Should().Be((until, ContentSourceCollectionStatus.NeedsAttention));
        summary.Attention.Should().Contain(item => item.Type == ContentSourceAttentionType.HostPaused);
        paced.PausedUntil.Should().Be(until);
    }

    [Fact]
    public async Task GetAllOverviews_ShouldCountAPostUnderTheSectionThatFoundItFirst_WhenAnotherFindsItLater()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var fashion = await FashionAsync(host, source);
        var theatre = (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source, Name = "Afisha · Theatre", Scope = new PipelineScope { Url = $"https://{Handle}/ru/theatre" },
        })).ValueOrThrow();
        var fashionRun = await RunAsync(host, fashion.Id, "capture", "completed", "exhausted", 1, 1, DayOne, DayOne.AddMinutes(1));
        var theatreRun = await RunAsync(host, theatre.Id, "capture", "completed", "exhausted", 1, 1, DayOne, DayOne.AddMinutes(1));

        foreach (var (key, first, later) in new[] { ("one", fashionRun, theatreRun), ("two", theatreRun, fashionRun), ("three", fashionRun, theatreRun) })
        {
            (await host.Posts.SaveCaptureAsync(source, first, host.Capture(Handle, key, key), ContentSourceHost.Envelope(key, key))).ValueOrThrow();
            host.Clock.Advance(TimeSpan.FromHours(1));
            (await host.Posts.SaveCaptureAsync(source, later, host.Capture(Handle, key, key + " again"),
                ContentSourceHost.Envelope(key, key + " again"))).ValueOrThrow();
        }

        (await SectionPostsAsync(host)).Should().BeEquivalentTo([(fashion.Id, 2), (theatre.Id, 1)]);
    }

    [Fact]
    public async Task GetAllOverviews_ShouldCountAMergedPostOnce_UnderTheSectionThatFoundTheFirstOfItsLinks()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var fashion = await FashionAsync(host, source);
        var theatre = (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source, Name = "Afisha · Theatre", Scope = new PipelineScope { Url = $"https://{Handle}/ru/theatre" },
        })).ValueOrThrow();
        var posts = new List<Guid>();
        foreach (var (key, pipeline) in new[] { ("early", theatre.Id), ("late", fashion.Id) })
        {
            var run = await RunAsync(host, pipeline, "capture", "completed", "exhausted", 1, 1, DayOne, DayOne.AddMinutes(1));
            posts.Add((await host.Posts.SaveCaptureAsync(source, run, host.Capture(Handle, key, key), ContentSourceHost.Envelope(key, key))).ValueOrThrow().Post.Id);
            host.Clock.Advance(TimeSpan.FromHours(1));
        }
        (await host.Posts.MergeAsync(posts[1], posts[0])).ValueOrThrow();

        (await host.Overview.GetAllOverviewsAsync()).ValueOrThrow().Single().PostCount.Should().Be(1);
        (await SectionPostsAsync(host)).Should().BeEquivalentTo([(fashion.Id, 0), (theatre.Id, 1)]);
    }

    [Fact]
    public async Task GetAllOverviews_ShouldCountAnImportedPost_OnlyWhileTheSourceHasOneSection()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var fashion = await FashionAsync(host, source);
        (await host.Posts.SaveCaptureAsync(source, null, host.Capture(Handle, "one", "one"), ContentSourceHost.Envelope("one", "one"))).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var theatre = (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source, Name = "Afisha · Theatre", Scope = new PipelineScope { Url = $"https://{Handle}/ru/theatre" },
        })).ValueOrThrow();
        (await host.Posts.SaveCaptureAsync(source, null, host.Capture(Handle, "two", "two"), ContentSourceHost.Envelope("two", "two"))).ValueOrThrow();

        (await host.Overview.GetAllOverviewsAsync()).ValueOrThrow().Single().PostCount.Should().Be(2);
        (await SectionPostsAsync(host)).Should().BeEquivalentTo([(fashion.Id, 1), (theatre.Id, 0)], "the second post counts for both sections at once, so for none first");
    }

    [Fact]
    public async Task PostCounts_ShouldNotReadTheCaptures()
    {
        await using var store = await ScfdTestDatabase.CreateMigratedAsync("sources");

        (await QueryPlan.ReadAsync(store, PostgresContentSourceOverviewReadRepository.SectionPostsSql))
            .Should().Contain("post_link_pipelines").And.NotContain("captures");
    }

    [Fact]
    public async Task PostCounts_ShouldReadOnlyTheMergedPosts()
    {
        await using var store = await ScfdTestDatabase.CreateMigratedAsync("sources");

        foreach (string sql in new[] { PostgresContentSourceOverviewReadRepository.PostCountsSql, PostgresContentSourceOverviewReadRepository.SectionPostsSql })
            (await QueryPlan.ReadAsync(store, sql))
                .Should().Contain("ix_posts_merged_into").And.NotContain("pk_posts").And.NotContain("ix_posts_last_updated");
    }

    [Fact]
    public async Task PostCounts_ShouldReadTheLinksAndTheirFindsFromIndexesAlone()
    {
        await using var store = await ScfdTestDatabase.CreateMigratedAsync("sources");

        (await QueryPlan.ReadAsync(store, PostgresContentSourceOverviewReadRepository.PostCountsSql))
            .Should().Contain("Index Only Scan using ix_post_links_post_content_source").And.Contain("Index Only Scan using ix_post_tags_done");
        (await QueryPlan.ReadAsync(store, PostgresContentSourceOverviewReadRepository.SectionPostsSql))
            .Should().Contain("Index Only Scan using ix_post_link_pipelines_first");
    }

    [Fact]
    public async Task GetAllOverviews_ShouldKeepTheLastSuccessfulPostFollowUpCapture_WhenTheLatestRunFailedOrWasCancelled()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var fashion = await FashionAsync(host, source);
        var completed = await RunAsync(host, fashion.Id, "capture", "completed", "exhausted", 3, 12, DayOne, DayOne.AddMinutes(5));
        await RunAsync(host, fashion.Id, "capture", "failed", null, 0, 0, DayOne.AddHours(1), DayOne.AddHours(1).AddMinutes(1));
        var cancelled = await RunAsync(host, fashion.Id, "capture", "cancelled", "cancelled", 0, 0, DayOne.AddHours(2),
            DayOne.AddHours(2).AddMinutes(1));

        var overview = (await host.Overview.GetAllOverviewsAsync()).ValueOrThrow().Should().ContainSingle().Subject;

        overview.LastPostFollowUpCapture.Should().Match<ContentSourcePostFollowUpCaptureModel>(last => last.RunId == cancelled && last.Status == RunStatus.Cancelled);
        overview.LastSuccessfulPostFollowUpCapture.Should().BeEquivalentTo(new ContentSourcePostFollowUpCaptureModel
        {
            RunId = completed, PipelineId = fashion.Id, At = DayOne.AddMinutes(5), Status = RunStatus.Completed, ReasonType = RunReasonType.Exhausted,
            NewPosts = 3, Found = 12,
        });
    }

    [Fact]
    public async Task GetAllOverviews_ShouldReadTheLastPostFollowUpCaptures_FromTheRunsThatCapturePostDetailsOnly()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var fashion = await FashionAsync(host, source);
        var capture = await RunAsync(host, fashion.Id, "capture", "completed", "exhausted", 3, 12, DayOne, DayOne.AddMinutes(5));
        await RunAsync(host, fashion.Id, "post_preview_capture", "completed", "exhausted", 0, 40, DayOne.AddHours(1), DayOne.AddHours(1).AddMinutes(1));
        await RunAsync(host, fashion.Id, "post_content_processing", "completed", "exhausted", 0, 0, DayOne.AddHours(2), DayOne.AddHours(2).AddMinutes(1));

        var paged = (await host.Overview.GetAllOverviewsAsync()).ValueOrThrow().Should().ContainSingle().Subject;

        paged.LastPostFollowUpCapture.Should().Match<ContentSourcePostFollowUpCaptureModel>(last => last.RunId == capture && last.Type == WorkType.Capture);
        paged.LastSuccessfulPostFollowUpCapture.Should().BeEquivalentTo(paged.LastPostFollowUpCapture, "pagination and processing capture no post details");

        var postFollowUpCapture = await RunAsync(host, fashion.Id, "post_follow_up_capture", "completed", "no_items", 0, 0, DayOne.AddHours(3),
            DayOne.AddHours(3).AddMinutes(1));
        var collected = (await host.Overview.GetAllOverviewsAsync()).ValueOrThrow().Single();

        collected.LastSuccessfulPostFollowUpCapture.Should().BeEquivalentTo(new ContentSourcePostFollowUpCaptureModel
        {
            RunId = postFollowUpCapture, PipelineId = fashion.Id, Type = WorkType.PostFollowUpCapture, At = DayOne.AddHours(3).AddMinutes(1),
            Status = RunStatus.Completed, ReasonType = RunReasonType.NoItems, NewPosts = 0, Found = 0,
        }, "a Post FollowUp Capture that found no new post still covered the pending posts");
        collected.LastPostFollowUpCapture.Should().BeEquivalentTo(collected.LastSuccessfulPostFollowUpCapture);
        collected.Status.Should().Be(ContentSourceCollectionStatus.Healthy);

        await RunAsync(host, fashion.Id, "post_preview_capture", "failed", "source_outcome", 0, 0, DayOne.AddHours(4), DayOne.AddHours(4).AddMinutes(1));
        var failed = (await host.Overview.GetAllOverviewsAsync()).ValueOrThrow().Single();

        failed.LastPostFollowUpCapture.Should().BeEquivalentTo(collected.LastPostFollowUpCapture);
        failed.Status.Should().Be(ContentSourceCollectionStatus.NeedsAttention, "the state still weighs the newest collection or processing run");
    }

    [Fact]
    public async Task GetAllContentSourcePosts_ShouldKeepTheFullListingGallery()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var images = Enumerable.Range(1, PostQueryConstants.MaxPostImages + 4)
            .Select(index => new PostMedia { Type = MediaType.Image, Url = $"https://{Handle}/photo-{index}.jpg" }).ToArray();
        (await host.Posts.SaveCaptureAsync(source, null, host.Capture(Handle, "listing", "A listing"),
            ContentSourceHost.Envelope("Listing", "A listing") with { Type = PostType.Listing, Media = images })).ValueOrThrow();
        (await host.Posts.SaveCaptureAsync(source, null, host.Capture(Handle, "event", "An event"),
            ContentSourceHost.Envelope("Event", "An event") with { Media = images })).ValueOrThrow();

        var posts = (await host.Overview.GetAllContentSourcePostsAsync(source)).ValueOrThrow();

        posts.Single(post => post.Type == PostType.Listing).ImageUrls.Should().Equal(images.Select(image => image.Url));
        posts.Single(post => post.Type == PostType.Event).ImageUrls.Should().Equal(images.Take(PostQueryConstants.MaxPostImages).Select(image => image.Url));
    }

    [Fact]
    public async Task QueryContentSourcePosts_ShouldRefreshCaptureFlagsWithoutRevisingThePost()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var capture = host.Capture(Handle, "listing", "A listing");
        var image = new PostMedia { Type = MediaType.Image, Url = $"https://{Handle}/photo.jpg" };
        var listing = ContentSourceHost.Envelope("Listing", "A listing") with { Type = PostType.Listing, Media = [image] };
        var created = (await host.Posts.SaveCaptureAsync(source, null, capture, listing)).ValueOrThrow();
        var query = new ContentSourcePostQuery { PostId = created.Post.Id, Limit = 1 };
        await host.ExecuteAsync("""
            INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url,outcome)
            VALUES(@id,@source,'image',@url,'fetch_gone')
            """, ("id", Guid.NewGuid()), ("source", source), ("url", image.Url));

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var warnings = listing with
        {
            Media = [],
            Flags = ["source_warning:photos_not_extracted", "source_warning:phone_reveal_required"],
        };
        var unchanged = (await host.Posts.SaveCaptureAsync(source, null,
            capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, warnings)).ValueOrThrow();
        var flagged = (await host.Overview.QueryContentSourcePostsAsync(source, query)).ValueOrThrow().Items.Single();

        unchanged.IsUpdated.Should().BeFalse();
        flagged.Revision.Should().Be(1);
        flagged.ImageUrls.Should().Equal(image.Url);
        flagged.CaptureFlags.Should().BeEquivalentTo(new[]
        {
            "source_warning:photos_not_extracted", "source_warning:phone_reveal_required", "photo_copy_failed",
        });

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        (await host.Posts.SaveCaptureAsync(source, null,
            capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, listing)).ValueOrThrow();
        var reviewed = (await host.Overview.QueryContentSourcePostsAsync(source, query)).ValueOrThrow().Items.Single();

        reviewed.Revision.Should().Be(1);
        reviewed.CaptureFlags.Should().Equal("photo_copy_failed");
    }

    [Fact]
    public async Task GetAllContentSourcePosts_ShouldListNewestFirst_WithTheSectionThatFirstCapturedEach()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var fashion = await FashionAsync(host, source);
        var run = await RunAsync(host, fashion.Id, "capture", "completed", "exhausted", 1, 1, DayOne, DayOne.AddMinutes(1));
        var concert = (await host.Posts.SaveCaptureAsync(source, run, host.Capture(Handle, "concert", "A concert"),
            ContentSourceHost.Envelope("Concert", "A concert") with
            {
                Dates = [new PostDate { RoleType = DateRoleType.End, Value = "2026-11-21", PrecisionLevel = DatePrecisionLevel.Day },
                    new PostDate { RoleType = DateRoleType.Start, Value = "2026-11-20T19:00", PrecisionLevel = DatePrecisionLevel.Minute }],
                PostedAt = new PostTimestamp { Value = "2026-11-12", PrecisionLevel = DatePrecisionLevel.Day },
                Location = new PostLocation
                {
                    Mentions = [
                        new LocationMention { Text = "Union Hall", Type = LocationType.Venue },
                        new LocationMention { Text = "Tashkent", Type = LocationType.City },
                    ],
                },
                Media = [new PostMedia { Type = MediaType.Video, Url = $"https://{Handle}/clip.mp4" },
                    new PostMedia { Type = MediaType.Image, Url = $"https://{Handle}/poster.jpg", FileRef = "files://stored/poster" }],
            })).ValueOrThrow();
        host.Clock.Advance(TimeSpan.FromDays(1));
        var lecture = (await host.Posts.SaveCaptureAsync(source, null, host.Capture(Handle, "lecture", "A lecture"),
            ContentSourceHost.Envelope("Lecture", "A lecture"))).ValueOrThrow();
        var elsewhere = await RegisterAsync(host, "voyage.uz");
        (await host.Posts.SaveCaptureAsync(elsewhere, null, host.Capture("voyage.uz", "trip", "A trip"),
            ContentSourceHost.Envelope("Trip", "A trip"))).ValueOrThrow();

        var posts = (await host.Overview.GetAllContentSourcePostsAsync(source)).ValueOrThrow();

        posts.Select(post => post.PostId).Should().Equal(lecture.Post.Id, concert.Post.Id);
        posts[0].Should().BeEquivalentTo(new ContentSourcePostModel
        {
            PostId = lecture.Post.Id, Title = "Lecture", Type = PostType.Event, Status = PostStatus.Live, Revision = 1,
            FirstSeenAt = DayOne.AddDays(1), LastUpdatedAt = DayOne.AddDays(1), Url = $"https://{Handle}/lecture", Language = "ru",
        });
        posts[1].Should().BeEquivalentTo(new ContentSourcePostModel
        {
            PostId = concert.Post.Id, Title = "Concert", Type = PostType.Event, Status = PostStatus.Live, Revision = 1,
            FirstSeenAt = DayOne, LastUpdatedAt = DayOne, PipelineId = fashion.Id, StartsAt = "2026-11-20T19:00", EndsAt = "2026-11-21", PostedAt = "2026-11-12", Url = $"https://{Handle}/concert",
            ImageUrl = $"https://{Handle}/poster.jpg", ImageUrls = [$"https://{Handle}/poster.jpg"], Language = "ru",
            Venue = "Union Hall", City = "Tashkent",
        });
        (await host.Overview.GetAllContentSourcePostsAsync(source, 1)).ValueOrThrow().Should().ContainSingle().Which.PostId.Should().Be(lecture.Post.Id);
    }

    [Fact]
    public async Task QueryContentSourcePosts_ShouldSortByPostedCollectedAndDeletedAcrossPages()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        const string handle = "events.example";
        var source = await RegisterAsync(host, handle);
        await CheckableAsync(host, source);
        (string Name, string Posted, string? Start, string? End)[] events =
        [
            ("ongoing-late", "2026-11-04", "2026-11-06", "2026-11-25"),
            ("finished", "2026-11-01", "2026-11-01", "2026-11-02"),
            ("upcoming-far", "2026-11-03", "2026-12-01", "2026-12-01"),
            ("undated", "2026-11-05", "2026-11", null),
            ("upcoming-near", "2026-11-02", "2026-11-10", "2026-11-11"),
            ("ongoing-soon", "2026-11-06", "2026-11-08", "2026-11-09"),
        ];
        foreach (var (name, posted, start, end) in events)
        {
            var dates = new List<PostDate>();
            bool inlineRange = name == "ongoing-soon";
            if (start is not null)
                dates.Add(new() { RoleType = DateRoleType.Start, Value = start, End = inlineRange ? end : null,
                    PrecisionLevel = start.Length == 7 ? DatePrecisionLevel.Month : DatePrecisionLevel.Day });
            if (end is not null && !inlineRange)
                dates.Add(new() { RoleType = DateRoleType.End, Value = end, PrecisionLevel = DatePrecisionLevel.Day });
            (await host.Posts.SaveCaptureAsync(source, null, host.Capture(handle, name, name),
                ContentSourceHost.Envelope(name, name) with
                {
                    PostedAt = new() { Value = posted, PrecisionLevel = DatePrecisionLevel.Day },
                    Dates = dates,
                })).ValueOrThrow();
        }

        foreach (var name in new[] { "finished", "upcoming-far" })
        {
            var missing = new LinkObservation
            {
                ExternalKey = host.Capture(handle, name, name).ExternalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_404", HttpStatus = 404,
            };
            (await host.Posts.ObserveLinkAsync(source, missing)).ValueOrThrow();
            host.Clock.Advance(TimeSpan.FromHours(6));
            (await host.Posts.ObserveLinkAsync(source, missing)).ValueOrThrow();
            host.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        var byPosted = new ContentSourcePostQuery { Limit = 3 };
        var first = (await host.Overview.QueryContentSourcePostsAsync(source, byPosted)).ValueOrThrow();
        var second = (await host.Overview.QueryContentSourcePostsAsync(source, byPosted with { Cursor = first.NextCursor })).ValueOrThrow();

        first.Items.Concat(second.Items).Select(post => post.Title)
            .Should().Equal("ongoing-soon", "undated", "ongoing-late", "upcoming-far", "upcoming-near", "finished");
        first.Matched.Should().Be(6);
        first.Total.Should().Be(6);
        second.NextCursor.Should().BeNull();
        first.Facets.Single(facet => facet.Key == ContentSourcePostFilterKeys.Availability).Options
            .Select(option => (option.Value, option.Label, option.Count)).Should().Equal(("live", "Live", 4), ("gone", "Gone", 2));

        var deleted = new ContentSourcePostQuery { SortType = ContentSourcePostSortType.Deleted, Limit = 3 };
        var deletedFirst = (await host.Overview.QueryContentSourcePostsAsync(source, deleted)).ValueOrThrow();
        var deletedSecond = (await host.Overview.QueryContentSourcePostsAsync(source, deleted with { Cursor = deletedFirst.NextCursor })).ValueOrThrow();

        deletedFirst.Items.Concat(deletedSecond.Items).Select(post => post.Title)
            .Should().Equal("upcoming-far", "finished", "ongoing-soon", "undated", "ongoing-late", "upcoming-near");
        deletedFirst.Items[0].GoneAt.Should().BeAfter(deletedFirst.Items[1].GoneAt!.Value);
        deletedSecond.Items.Should().OnlyContain(post => post.GoneAt == null);
        (await host.Overview.QueryContentSourcePostsAsync(source, byPosted with { Cursor = deletedFirst.NextCursor }))
            .Should().BeOfType<Result<ContentSourcePostPage>.Failure>();

        var collected = (await host.Overview.QueryContentSourcePostsAsync(source, new ContentSourcePostQuery { SortType = ContentSourcePostSortType.Collected })).ValueOrThrow();
        collected.Items.Should().HaveCount(6).And.BeInDescendingOrder(post => post.FirstSeenAt);

        var gone = (await host.Overview.QueryContentSourcePostsAsync(source, byPosted with
        {
            Filters = new Dictionary<string, IReadOnlyList<string>> { [ContentSourcePostFilterKeys.Availability] = ["gone"], ["eventTimingType"] = ["ongoing"] },
        })).ValueOrThrow();

        gone.Items.Select(post => post.Title).Should().Equal("upcoming-far", "finished");
        gone.Ignored.Should().Equal("eventTimingType");
        gone.Items.Should().OnlyContain(post => post.EventTimingType != null);
    }

    [Fact]
    public async Task PostResolve_ShouldWriteRevisions_OnCreateChangeStateAndMerge()
    {
        await using var host = await ContentSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        await CheckableAsync(host, source);
        var capture = host.Capture(Handle, "concert", "A concert");
        var created = (await host.Posts.SaveCaptureAsync(source, null, capture, ContentSourceHost.Envelope("Concert", "A concert"))).ValueOrThrow();
        var post = created.Post.Id;

        (await Revisions(host, post)).Should().ContainSingle().Which.Should().BeEquivalentTo(new PostRevisionModel
        {
            Revision = 1, At = DayOne, UpdatedFields = [PostRevisionConstants.Created],
        });

        host.Clock.Advance(TimeSpan.FromHours(1));
        (await host.Posts.SaveCaptureAsync(source, null,
            capture with { ContentProjection = "A concert, moved", CapturedAtUtc = host.Clock.GetUtcNow() },
            ContentSourceHost.Envelope("Concert moved", "A concert") with
            {
                Dates = [new PostDate { RoleType = DateRoleType.Start, Value = "2026-11-21", PrecisionLevel = DatePrecisionLevel.Day }],
                Extraction = new ExtractionStamp { NormVersion = "test@2", RulesVersion = "test@2" },
            })).ValueOrThrow();
        var changed = await Revisions(host, post);

        changed.Select(revision => revision.Revision).Should().Equal(2, 1);
        changed[0].Should().BeEquivalentTo(new PostRevisionModel { Revision = 2, At = DayOne.AddHours(1), UpdatedFields = ["dates", "title"] });

        host.Clock.Advance(TimeSpan.FromHours(1));
        (await host.Posts.ObserveLinkAsync(source, new LinkObservation
        {
            ExternalKey = "concert", SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410,
        })).ValueOrThrow().Status.Should().Be(PostStatus.Gone);
        (await Revisions(host, post))[0].Should().BeEquivalentTo(new PostRevisionModel { Revision = 3, At = DayOne.AddHours(2), UpdatedFields = [] },
            "a state change raises the revision with no base field changed");

        var other = (await host.Posts.SaveCaptureAsync(source, null, host.Capture(Handle, "other", "Another"),
            ContentSourceHost.Envelope("Other", "Another"))).ValueOrThrow().Post.Id;
        (await host.Posts.MergeAsync(other, post)).ValueOrThrow();

        (await Revisions(host, post)).Select(revision => revision.Revision).Should().Equal(4, 3, 2, 1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_revisions WHERE post_id=@post", ("post", post))).Should().Be(4);

        await host.ExecuteAsync("DELETE FROM scfd.post_revisions WHERE post_id=@post", ("post", other));

        (await Revisions(host, other)).Should().BeEmpty("a post from before the revision log has no rows");
    }

    /// <summary>Reads the sections' post counts; sections made at one moment come in no fixed order.</summary>
    private static async Task<IEnumerable<(Guid Section, int Posts)>> SectionPostsAsync(ContentSourceHost host)
    {
        return (await host.Overview.GetAllOverviewsAsync()).ValueOrThrow().Single().Sections.Select(section => (section.PipelineId, section.Posts));
    }

    private static async Task<IReadOnlyList<PostRevisionModel>> Revisions(ContentSourceHost host, Guid post)
    {
        return (await host.Overview.GetAllPostRevisionsAsync(post)).ValueOrThrow();
    }

    private static async Task<Guid> RegisterAsync(
        ContentSourceHost host,
        string handle = Handle,
        string? name = null,
        string? publisher = null)
    {
        return (await host.Registry.Declarer(host.Services).DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap, name) with { ContentPublisherKey = await host.Registry.Declarer().PublisherKeyAsync(publisher ?? handle) },
        })).ValueOrThrow().Id;
    }

    private static async Task CheckableAsync(ContentSourceHost host, Guid source)
    {
        (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source, Name = "Checkable", Scope = new PipelineScope { Url = "https://checkable.example/" },
            Schedules = [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }],
        })).ValueOrThrow();
    }

    private static async Task<PipelineModel> FashionAsync(ContentSourceHost host, Guid source)
    {
        return (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source, Name = "Afisha · Ocharo", Scope = new PipelineScope { Url = $"https://{Handle}/ru/fashion" },
            Limits = new PipelineLimits { MaxPages = 5 },
            Schedules =
            [
                new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) },
                new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromDays(1) },
            ],
        })).ValueOrThrow();
    }

    /// <summary>Writes a run row as the engine leaves it, with the case's status, counters and outcome.</summary>
    private static async Task<Guid> RunAsync(
        ContentSourceHost host,
        Guid pipeline,
        string kind,
        string status,
        string? reason,
        int captured,
        int discovered,
        DateTimeOffset queuedAt,
        DateTimeOffset? finishedAt,
        string? outcome = null,
        string? message = null)
    {
        var id = Guid.CreateVersion7(queuedAt);
        await host.ExecuteAsync("""
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,status,completion_reason_type,captured,discovered,
                fetch_outcome_type,message,queued_at,started_at,finished_at)
            SELECT @id,id,@kind,'manual',@queued,@status,NULLIF(@reason,''),@captured,@discovered,NULLIF(@outcome,''),NULLIF(@message,''),
                @queued,@queued,CASE WHEN @finished THEN @finishedAt END
            FROM scfd.pipelines WHERE id=@pipeline
            """, ("id", id), ("kind", kind), ("queued", queuedAt), ("status", status), ("reason", reason ?? ""), ("captured", captured),
            ("discovered", discovered), ("outcome", outcome ?? ""), ("message", message ?? ""), ("finished", finishedAt is not null),
            ("finishedAt", finishedAt ?? queuedAt), ("pipeline", pipeline));

        return id;
    }
}
