using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Enums;
using AwesomeAssertions;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Delivery.Posts.Constants;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Steps;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostPublishers.Models;
using WoW.Two.Sdk.Beta.Be.SocialMedia.PostSources.Enums;

namespace Scfd.Tests.Integration.Sources;

/// <summary>The Sources reads over PostgreSQL: one source with two sections, a partial capture run, a refused check run,
/// posts first seen on two days, a subscriber and a paused host lane — every overview field asserted.</summary>
public sealed class PostSourceOverviewStoreTests
{
    private const string Handle = "www.afisha.uz";
    private static readonly DateTimeOffset DayOne = new(2026, 11, 9, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ListOverview_ShouldDescribeEveryField_WhenThePostSourceHasCollected()
    {
        await using var host = await PostSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var publisher = PostSourceHost.Value(await host.Publishers.DeclarePostPublisherAsync(new PostPublisherSpec { Logo = PostPublisherTestLogo.Svg, Key = "afisha", Name = "Afisha", Description = "Event listings." }));
        PostSourceHost.Value(await host.Registry.UpdatePostSourceAsync(source, new PostSourceUpdate { Name = "Afisha.uz", PostPublisherId = publisher.Id }));
        var fashion = await FashionAsync(host, source);
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var theatre = PostSourceHost.Value(await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = source, Name = "Afisha · Theatre", Scope = new PipelineScope { Url = $"https://{Handle}/ru/theatre" },
            Schedules = [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromDays(1) }],
        }));

        // Day one: a capture run that stopped at its page limit captures two posts.
        var capture = await RunAsync(host, fashion.Id, "capture", "partial", "page_limit", 4, 23, DayOne, DayOne.AddMinutes(5));
        host.Clock.Advance(TimeSpan.FromMinutes(3));
        PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, capture, host.Capture(Handle, "concert", "A concert"),
            PostSourceHost.Envelope("Concert", "A concert")));
        PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, capture, host.Capture(Handle, "expo", "An expo"),
            PostSourceHost.Envelope("Expo", "An expo")));

        // Day two: a post with no run, a check run refused by a challenge, a subscriber, the operator's pace and a paused lane.
        host.Clock.Advance(new DateTimeOffset(2026, 11, 10, 9, 0, 0, TimeSpan.Zero) - host.Clock.GetUtcNow());
        var now = host.Clock.GetUtcNow();
        PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, null, host.Capture(Handle, "lecture", "A lecture"),
            PostSourceHost.Envelope("Lecture", "A lecture")));
        var check = await RunAsync(host, theatre.Id, "check", "partial", "source_outcome", 0, 0, now.AddMinutes(-50), now.AddMinutes(-49),
            "challenge", "captcha wall");
        PostSourceHost.Value(await host.Delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = host.TenantId, PipelineId = fashion.Id, BackfillModeType = BackfillModeType.None,
        }));
        var due = now.AddHours(2);
        await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@due WHERE pipeline_id=@pipeline", ("due", due), ("pipeline", fashion.Id));
        await host.ExecuteAsync("UPDATE scfd.schedules SET next_due_at=@due WHERE pipeline_id=@pipeline", ("due", now.AddHours(1)), ("pipeline", theatre.Id));
        PostSourceHost.Value(await host.Runs.SetReadingPaceAsync(source, 5000));
        await host.ExecuteAsync("""
            INSERT INTO scfd.host_lane(host_key,lane,consecutive_failures,last_challenge_type,paused_until)
            VALUES(@host,'default',3,'captcha',@until)
            """, ("host", Handle), ("until", now.AddMinutes(30)));

        var overview = PostSourceHost.Value(await host.Overview.ListOverviewAsync()).Should().ContainSingle().Subject;

        overview.Should().Match<PostSourceOverviewModel>(value => value.PostSourceId == source && value.Name == "Afisha.uz" && value.Type == PostSourceType.Web
            && value.Url.IdnHost == Handle && value.PostPublisherId == publisher.Id && value.Status == PostSourceCollectionStatus.NeedsAttention && value.NextPostFollowUpCaptureAt == due);
        overview.LastPostFollowUpCapture.Should().BeEquivalentTo(new PostSourcePostFollowUpCaptureModel
        {
            RunId = capture, PipelineId = fashion.Id, At = DayOne.AddMinutes(5), Status = RunStatus.Partial, ReasonType = RunReasonType.PageLimit, NewPosts = 4, Found = 23,
        });
        overview.LastSuccessfulPostFollowUpCapture.Should().BeEquivalentTo(overview.LastPostFollowUpCapture, "a partial run still stored posts");
        overview.NewPostsDaily.Should().Equal(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2, 1);
        overview.Sections.Select(section => section.PipelineId).Should().Equal(fashion.Id, theatre.Id);
        overview.Sections[0].Should().BeEquivalentTo(new PostSourceSectionModel
        {
            PipelineId = fashion.Id, Name = "Afisha · Ocharo", Url = $"https://{Handle}/ru/fashion", IsCollecting = true, IsPaused = false,
            PostFollowUpCaptureType = WorkType.Capture, NextWorkType = WorkType.Capture,
            CaptureEvery = TimeSpan.FromHours(6), CheckEvery = TimeSpan.FromDays(1), MaxPages = 5,
            LastRun = new PostSourceSectionRunModel
            {
                RunId = capture, Type = WorkType.Capture, At = DayOne.AddMinutes(5), Status = RunStatus.Partial, ReasonType = RunReasonType.PageLimit, NewPosts = 4, Found = 23,
            },
            NextDueAt = due, Posts = 2, Subscribers = 1,
        });
        overview.Sections[1].Should().BeEquivalentTo(new PostSourceSectionModel
        {
            PipelineId = theatre.Id, Name = "Afisha · Theatre", Url = $"https://{Handle}/ru/theatre", IsCollecting = false, IsPaused = false,
            CaptureEvery = null, CheckEvery = TimeSpan.FromDays(1), MaxPages = null,
            LastRun = new PostSourceSectionRunModel
            {
                RunId = check, Type = WorkType.Check, At = now.AddMinutes(-49), Status = RunStatus.Partial, ReasonType = RunReasonType.SourceOutcome, NewPosts = 0, Found = 0,
            },
            NextDueAt = null, Posts = 0, Subscribers = 0,
        });
        overview.Health.Should().BeEquivalentTo(new PostSourceHealthModel
        {
            HostKey = Handle, MinDelayMs = 5000, PausedUntil = now.AddMinutes(30), PauseReasonType = FetchOutcomeType.Challenge, ConsecutiveFailures = 3,
            LastRefusal = new PostSourceRefusalModel { At = now.AddMinutes(-49), OutcomeType = FetchOutcomeType.Challenge, Message = "captcha wall" },
        });

        await host.ExecuteAsync("UPDATE scfd.host_lane SET paused_until=NULL,consecutive_failures=0 WHERE host_key=@host", ("host", Handle));

        PostSourceHost.Value(await host.Overview.ListOverviewAsync())[0].Status.Should().Be(PostSourceCollectionStatus.Healthy);

        await RunAsync(host, theatre.Id, "check", "queued", null, 0, 0, now, null);

        PostSourceHost.Value(await host.Overview.ListOverviewAsync())[0].Status.Should().Be(PostSourceCollectionStatus.Collecting);

        await host.ExecuteAsync("UPDATE scfd.host_lane SET paused_until=@until WHERE host_key=@host",
            ("until", now.AddMinutes(30)), ("host", Handle));

        PostSourceHost.Value(await host.Overview.ListOverviewAsync())[0].Status.Should().Be(PostSourceCollectionStatus.NeedsAttention);
    }

    [Fact]
    public async Task ListOverview_ShouldKeepTheLastSuccessfulPostFollowUpCapture_WhenTheLatestRunFailedOrWasCancelled()
    {
        await using var host = await PostSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var fashion = await FashionAsync(host, source);
        var completed = await RunAsync(host, fashion.Id, "capture", "completed", "exhausted", 3, 12, DayOne, DayOne.AddMinutes(5));
        await RunAsync(host, fashion.Id, "capture", "failed", null, 0, 0, DayOne.AddHours(1), DayOne.AddHours(1).AddMinutes(1));
        var cancelled = await RunAsync(host, fashion.Id, "capture", "cancelled", "cancelled", 0, 0, DayOne.AddHours(2),
            DayOne.AddHours(2).AddMinutes(1));

        var overview = PostSourceHost.Value(await host.Overview.ListOverviewAsync()).Should().ContainSingle().Subject;

        overview.LastPostFollowUpCapture.Should().Match<PostSourcePostFollowUpCaptureModel>(last => last.RunId == cancelled && last.Status == RunStatus.Cancelled);
        overview.LastSuccessfulPostFollowUpCapture.Should().BeEquivalentTo(new PostSourcePostFollowUpCaptureModel
        {
            RunId = completed, PipelineId = fashion.Id, At = DayOne.AddMinutes(5), Status = RunStatus.Completed, ReasonType = RunReasonType.Exhausted,
            NewPosts = 3, Found = 12,
        });
    }

    [Fact]
    public async Task ListOverview_ShouldReadTheLastPostFollowUpCaptures_FromTheRunsThatCapturePostDetailsOnly()
    {
        await using var host = await PostSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var fashion = await FashionAsync(host, source);
        var capture = await RunAsync(host, fashion.Id, "capture", "completed", "exhausted", 3, 12, DayOne, DayOne.AddMinutes(5));
        await RunAsync(host, fashion.Id, "post_preview_capture", "completed", "exhausted", 0, 40, DayOne.AddHours(1), DayOne.AddHours(1).AddMinutes(1));
        await RunAsync(host, fashion.Id, "post_content_processing", "completed", "exhausted", 0, 0, DayOne.AddHours(2), DayOne.AddHours(2).AddMinutes(1));

        var paged = PostSourceHost.Value(await host.Overview.ListOverviewAsync()).Should().ContainSingle().Subject;

        paged.LastPostFollowUpCapture.Should().Match<PostSourcePostFollowUpCaptureModel>(last => last.RunId == capture && last.Type == WorkType.Capture);
        paged.LastSuccessfulPostFollowUpCapture.Should().BeEquivalentTo(paged.LastPostFollowUpCapture, "pagination and processing capture no post details");

        var postFollowUpCapture = await RunAsync(host, fashion.Id, "post_follow_up_capture", "completed", "no_items", 0, 0, DayOne.AddHours(3),
            DayOne.AddHours(3).AddMinutes(1));
        var collected = PostSourceHost.Value(await host.Overview.ListOverviewAsync()).Single();

        collected.LastSuccessfulPostFollowUpCapture.Should().BeEquivalentTo(new PostSourcePostFollowUpCaptureModel
        {
            RunId = postFollowUpCapture, PipelineId = fashion.Id, Type = WorkType.PostFollowUpCapture, At = DayOne.AddHours(3).AddMinutes(1),
            Status = RunStatus.Completed, ReasonType = RunReasonType.NoItems, NewPosts = 0, Found = 0,
        }, "a Post FollowUp Capture that found no new post still covered the pending posts");
        collected.LastPostFollowUpCapture.Should().BeEquivalentTo(collected.LastSuccessfulPostFollowUpCapture);
        collected.Status.Should().Be(PostSourceCollectionStatus.Healthy);

        await RunAsync(host, fashion.Id, "post_preview_capture", "failed", "source_outcome", 0, 0, DayOne.AddHours(4), DayOne.AddHours(4).AddMinutes(1));
        var failed = PostSourceHost.Value(await host.Overview.ListOverviewAsync()).Single();

        failed.LastPostFollowUpCapture.Should().BeEquivalentTo(collected.LastPostFollowUpCapture);
        failed.Status.Should().Be(PostSourceCollectionStatus.NeedsAttention, "the state still weighs the newest collection or processing run");
    }

    [Fact]
    public async Task ListPostSourcePosts_ShouldKeepTheFullListingGallery()
    {
        await using var host = await PostSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var images = Enumerable.Range(1, PostQueryConstants.MaxPostImages + 4)
            .Select(index => new PostMedia { Type = MediaType.Image, Url = $"https://{Handle}/photo-{index}.jpg" }).ToArray();
        PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, null, host.Capture(Handle, "listing", "A listing"),
            PostSourceHost.Envelope("Listing", "A listing") with { Type = PostType.Listing, Media = images }));
        PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, null, host.Capture(Handle, "event", "An event"),
            PostSourceHost.Envelope("Event", "An event") with { Media = images }));

        var posts = PostSourceHost.Value(await host.Overview.ListPostSourcePostsAsync(source));

        posts.Single(post => post.Type == PostType.Listing).ImageUrls.Should().Equal(images.Select(image => image.Url));
        posts.Single(post => post.Type == PostType.Event).ImageUrls.Should().Equal(images.Take(PostQueryConstants.MaxPostImages).Select(image => image.Url));
    }

    [Fact]
    public async Task QueryPostSourcePosts_ShouldRefreshCaptureFlagsWithoutRevisingThePost()
    {
        await using var host = await PostSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var capture = host.Capture(Handle, "listing", "A listing");
        var image = new PostMedia { Type = MediaType.Image, Url = $"https://{Handle}/photo.jpg" };
        var listing = PostSourceHost.Envelope("Listing", "A listing") with { Type = PostType.Listing, Media = [image] };
        var created = PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, null, capture, listing));
        var query = new PostSourcePostQuery { PostId = created.Post.Id, Limit = 1 };
        await host.ExecuteAsync("""
            INSERT INTO scfd.source_assets(id,post_source_id,kind,origin_url,outcome)
            VALUES(@id,@source,'image',@url,'fetch_gone')
            """, ("id", Guid.NewGuid()), ("source", source), ("url", image.Url));

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var warnings = listing with
        {
            Media = [],
            Flags = ["source_warning:photos_not_extracted", "source_warning:phone_reveal_required"],
        };
        var unchanged = PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, null,
            capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, warnings));
        var flagged = PostSourceHost.Value(await host.Overview.QueryPostSourcePostsAsync(source, query)).Items.Single();

        unchanged.IsUpdated.Should().BeFalse();
        flagged.Revision.Should().Be(1);
        flagged.ImageUrls.Should().Equal(image.Url);
        flagged.CaptureFlags.Should().BeEquivalentTo(new[]
        {
            "source_warning:photos_not_extracted", "source_warning:phone_reveal_required", "photo_copy_failed",
        });

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, null,
            capture with { CapturedAtUtc = host.Clock.GetUtcNow() }, listing));
        var reviewed = PostSourceHost.Value(await host.Overview.QueryPostSourcePostsAsync(source, query)).Items.Single();

        reviewed.Revision.Should().Be(1);
        reviewed.CaptureFlags.Should().Equal("photo_copy_failed");
    }

    [Fact]
    public async Task ListPostSourcePosts_ShouldListNewestFirst_WithTheSectionThatFirstCapturedEach()
    {
        await using var host = await PostSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        var fashion = await FashionAsync(host, source);
        var run = await RunAsync(host, fashion.Id, "capture", "completed", "exhausted", 1, 1, DayOne, DayOne.AddMinutes(1));
        var concert = PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, run, host.Capture(Handle, "concert", "A concert"),
            PostSourceHost.Envelope("Concert", "A concert") with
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
            }));
        host.Clock.Advance(TimeSpan.FromDays(1));
        var lecture = PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, null, host.Capture(Handle, "lecture", "A lecture"),
            PostSourceHost.Envelope("Lecture", "A lecture")));
        var elsewhere = await RegisterAsync(host, "voyage.uz");
        PostSourceHost.Value(await host.Posts.SaveCaptureAsync(elsewhere, null, host.Capture("voyage.uz", "trip", "A trip"),
            PostSourceHost.Envelope("Trip", "A trip")));

        var posts = PostSourceHost.Value(await host.Overview.ListPostSourcePostsAsync(source));

        posts.Select(post => post.PostId).Should().Equal(lecture.Post.Id, concert.Post.Id);
        posts[0].Should().BeEquivalentTo(new PostSourcePostModel
        {
            PostId = lecture.Post.Id, Title = "Lecture", Type = PostType.Event, Status = PostStatus.Live, Revision = 1,
            FirstSeenAt = DayOne.AddDays(1), LastUpdatedAt = DayOne.AddDays(1), Url = $"https://{Handle}/lecture", Language = "ru",
        });
        posts[1].Should().BeEquivalentTo(new PostSourcePostModel
        {
            PostId = concert.Post.Id, Title = "Concert", Type = PostType.Event, Status = PostStatus.Live, Revision = 1,
            FirstSeenAt = DayOne, LastUpdatedAt = DayOne, PipelineId = fashion.Id, StartsAt = "2026-11-20T19:00", EndsAt = "2026-11-21", PostedAt = "2026-11-12", Url = $"https://{Handle}/concert",
            ImageUrl = $"https://{Handle}/poster.jpg", ImageUrls = [$"https://{Handle}/poster.jpg"], Language = "ru",
            Venue = "Union Hall", City = "Tashkent",
        });
        PostSourceHost.Value(await host.Overview.ListPostSourcePostsAsync(source, 1)).Should().ContainSingle().Which.PostId.Should().Be(lecture.Post.Id);
    }

    [Fact]
    public async Task QueryPostSourcePosts_ShouldSortByPostedCollectedAndDeletedAcrossPages()
    {
        await using var host = await PostSourceHost.StartAsync(DayOne);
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
            PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, null, host.Capture(handle, name, name),
                PostSourceHost.Envelope(name, name) with
                {
                    PostedAt = new() { Value = posted, PrecisionLevel = DatePrecisionLevel.Day },
                    Dates = dates,
                }));
        }

        foreach (var name in new[] { "finished", "upcoming-far" })
        {
            var missing = new LinkObservation
            {
                ExternalKey = host.Capture(handle, name, name).ExternalKey, SignalType = LinkSignalType.StrongNegative, Reason = "direct_404", HttpStatus = 404,
            };
            PostSourceHost.Value(await host.Posts.ObserveLinkAsync(source, missing));
            host.Clock.Advance(TimeSpan.FromHours(6));
            PostSourceHost.Value(await host.Posts.ObserveLinkAsync(source, missing));
            host.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        var byPosted = new PostSourcePostQuery { Limit = 3 };
        var first = PostSourceHost.Value(await host.Overview.QueryPostSourcePostsAsync(source, byPosted));
        var second = PostSourceHost.Value(await host.Overview.QueryPostSourcePostsAsync(source, byPosted with { Cursor = first.NextCursor }));

        first.Items.Concat(second.Items).Select(post => post.Title)
            .Should().Equal("ongoing-soon", "undated", "ongoing-late", "upcoming-far", "upcoming-near", "finished");
        first.Matched.Should().Be(6);
        first.Total.Should().Be(6);
        second.NextCursor.Should().BeNull();
        first.Facets.Single(facet => facet.Key == PostSourcePostFilterKeys.Availability).Options
            .Should().Equal(new PostSourcePostFacetOption("live", "Live", 4), new PostSourcePostFacetOption("gone", "Gone", 2));

        var deleted = new PostSourcePostQuery { SortType = PostSourcePostSortType.Deleted, Limit = 3 };
        var deletedFirst = PostSourceHost.Value(await host.Overview.QueryPostSourcePostsAsync(source, deleted));
        var deletedSecond = PostSourceHost.Value(await host.Overview.QueryPostSourcePostsAsync(source, deleted with { Cursor = deletedFirst.NextCursor }));

        deletedFirst.Items.Concat(deletedSecond.Items).Select(post => post.Title)
            .Should().Equal("upcoming-far", "finished", "ongoing-soon", "undated", "ongoing-late", "upcoming-near");
        deletedFirst.Items[0].GoneAt.Should().BeAfter(deletedFirst.Items[1].GoneAt!.Value);
        deletedSecond.Items.Should().OnlyContain(post => post.GoneAt == null);
        (await host.Overview.QueryPostSourcePostsAsync(source, byPosted with { Cursor = deletedFirst.NextCursor }))
            .Should().BeOfType<Result<PostSourcePostPage>.Failure>();

        var collected = PostSourceHost.Value(await host.Overview.QueryPostSourcePostsAsync(source, new PostSourcePostQuery { SortType = PostSourcePostSortType.Collected }));
        collected.Items.Should().HaveCount(6).And.BeInDescendingOrder(post => post.FirstSeenAt);

        var gone = PostSourceHost.Value(await host.Overview.QueryPostSourcePostsAsync(source, byPosted with
        {
            Filters = new Dictionary<string, IReadOnlyList<string>> { [PostSourcePostFilterKeys.Availability] = ["gone"], ["eventTimingType"] = ["ongoing"] },
        }));

        gone.Items.Select(post => post.Title).Should().Equal("upcoming-far", "finished");
        gone.Ignored.Should().Equal("eventTimingType");
        gone.Items.Should().OnlyContain(post => post.EventTimingType != null);
    }

    [Fact]
    public async Task PostResolve_ShouldWriteRevisions_OnCreateChangeStateAndMerge()
    {
        await using var host = await PostSourceHost.StartAsync(DayOne);
        var source = await RegisterAsync(host);
        await CheckableAsync(host, source);
        var capture = host.Capture(Handle, "concert", "A concert");
        var created = PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, null, capture, PostSourceHost.Envelope("Concert", "A concert")));
        var post = created.Post.Id;

        (await Revisions(host, post)).Should().ContainSingle().Which.Should().BeEquivalentTo(new PostRevisionModel
        {
            Revision = 1, At = DayOne, UpdatedFields = [PostRevisionConstants.Created],
        });

        host.Clock.Advance(TimeSpan.FromHours(1));
        PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, null,
            capture with { ContentProjection = "A concert, moved", CapturedAtUtc = host.Clock.GetUtcNow() },
            PostSourceHost.Envelope("Concert moved", "A concert") with
            {
                Dates = [new PostDate { RoleType = DateRoleType.Start, Value = "2026-11-21", PrecisionLevel = DatePrecisionLevel.Day }],
                Extraction = new ExtractionStamp { NormVersion = "test@2", RulesVersion = "test@2" },
            }));
        var changed = await Revisions(host, post);

        changed.Select(revision => revision.Revision).Should().Equal(2, 1);
        changed[0].Should().BeEquivalentTo(new PostRevisionModel { Revision = 2, At = DayOne.AddHours(1), UpdatedFields = ["dates", "title"] });

        host.Clock.Advance(TimeSpan.FromHours(1));
        PostSourceHost.Value(await host.Posts.ObserveLinkAsync(source, new LinkObservation
        {
            ExternalKey = "concert", SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410,
        })).Status.Should().Be(PostStatus.Gone);
        (await Revisions(host, post))[0].Should().BeEquivalentTo(new PostRevisionModel { Revision = 3, At = DayOne.AddHours(2), UpdatedFields = [] },
            "a state change raises the revision with no base field changed");

        var other = PostSourceHost.Value(await host.Posts.SaveCaptureAsync(source, null, host.Capture(Handle, "other", "Another"),
            PostSourceHost.Envelope("Other", "Another"))).Post.Id;
        PostSourceHost.Value(await host.Posts.MergeAsync(other, post));

        (await Revisions(host, post)).Select(revision => revision.Revision).Should().Equal(4, 3, 2, 1);
        (await host.ScalarAsync<long>("SELECT count(*) FROM scfd.post_revisions WHERE post_id=@post", ("post", post))).Should().Be(4);

        await host.ExecuteAsync("DELETE FROM scfd.post_revisions WHERE post_id=@post", ("post", other));

        (await Revisions(host, other)).Should().BeEmpty("a post from before the revision log has no rows");
    }

    private static async Task<IReadOnlyList<PostRevisionModel>> Revisions(PostSourceHost host, Guid post) =>
        PostSourceHost.Value(await host.Overview.ListPostRevisionsAsync(post));

    private static async Task<Guid> RegisterAsync(PostSourceHost host, string handle = Handle) =>
        PostSourceHost.Value(await host.Registry.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.Web(handle, PostSourceReadMethod.Sitemap) with { PostPublisherKey = await host.Registry.Declarer().PublisherKeyAsync(handle) },
        })).Id;

    private static async Task CheckableAsync(PostSourceHost host, Guid source) =>
        PostSourceHost.Value(await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = source, Name = "Checkable", Scope = new PipelineScope { Url = "https://checkable.example/" },
            Schedules = [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Manual }],
        }));

    private static async Task<PipelineModel> FashionAsync(PostSourceHost host, Guid source) =>
        PostSourceHost.Value(await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            PostSourceId = source, Name = "Afisha · Ocharo", Scope = new PipelineScope { Url = $"https://{Handle}/ru/fashion" },
            Limits = new PipelineLimits { MaxPages = 5 },
            Schedules =
            [
                new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) },
                new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromDays(1) },
            ],
        }));

    /// <summary>Writes a run row as the engine leaves it, so the case controls its status, counters and outcome.</summary>
    private static async Task<Guid> RunAsync(PostSourceHost host, Guid pipeline, string kind, string status, string? reason, int captured,
        int discovered, DateTimeOffset queuedAt, DateTimeOffset? finishedAt, string? outcome = null, string? message = null)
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
