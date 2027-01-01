using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Api;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Ai.Runs;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Testing;

namespace Scfd.Tests.E2E.Contract;

/// <summary>Holds the ids the console's reads name.</summary>
internal sealed record ConsoleSeeded(
    Guid Events,
    Guid Listings,
    Guid FollowUp,
    Guid Preview,
    Guid FailedRun,
    Guid Post,
    Guid MergedPost,
    Guid ListingPost,
    Guid FailedPost,
    Guid Channel,
    Guid Subject,
    Guid MergedSubject,
    Guid GoneSubject);

/// <summary>Fills a host with made-up data in which the console's optional fields hold a value.</summary>
/// <remarks>What only a running worker writes, such as run outcomes and host health, goes into the store.</remarks>
internal sealed class ConsoleContractSeed(
    WebApiTestHost<Program> host,
    HttpClient client,
    NpgsqlDataSource database,
    ScriptedAiModelCaller caller)
{
    private const string EventsHost = "events.example.test";
    private const string ContentHash = "sha256(convert_to(COALESCE(p.base->>'title','') || chr(31) || COALESCE(p.base->>'text',''),'UTF8'))";

    public async Task<ConsoleSeeded> RunAsync(ConsoleFixtureCatalog catalog)
    {
        var declarer = new HostSourceDeclarer(host.Services);
        var events = (await declarer.DeclareSiteAsync(EventsHost)).Id;
        var listings = (await declarer.DeclareAsync(
            ContentSourceSpecs.Web(ConsoleFixtureAdapter.Host, ContentSourceReadMethod.Page), ConsoleFixtureAdapter.Host)).Id;
        var absent = (await declarer.DeclareSiteAsync("absent.example.test")).Id;
        catalog.Link(events, listings);
        await RegisterPromptsAsync();
        var tenant = await PostAsync("/api/tenants", new { slug = "console-pages", name = "Console pages" });

        var followUp = await PipelineAsync(events, "Events board", null,
            new
            {
                type = "postFollowUpCapture", modeType = "interval", every = "PT1H", maxEvery = "PT6H",
                window = new { start = "08:00:00", end = "20:00:00" },
                stage = new { batchSize = 50, gapMs = 2000, parallel = 2, startsOn = "2026-11-01" },
            },
            new
            {
                type = "postContentProcessing", modeType = "manual",
                stage = new
                {
                    batchSize = 10, titleContains = "fair", publishedSinceUtc = "2026-01-01T00:00:00Z",
                    processor = ConsoleFixtureProcessor.ProcessorKey, model = "fixture/model", promptVersion = 1,
                },
            },
            new { type = "check", modeType = "interval", every = "PT6H" });
        var preview = await PipelineAsync(listings, "Rentals", ConsoleFixtureAdapter.Section,
            new { type = "postPreviewCapture", modeType = "cron", cron = "0 6 * * *", timeZone = "Asia/Tashkent", stage = new { batchSize = 20, walkType = "full" } });
        var stopped = await PipelineAsync(events, "Archive", $"https://{EventsHost}/archive",
            new { type = "postFollowUpCapture", modeType = "interval", every = "PT2H", stage = new { batchSize = 5, isDisabled = false } });
        await PipelineAsync(absent, "Absent package", null, new { type = "capture", modeType = "interval", every = "PT6H" });
        await PostAsync($"/api/pipelines/{preview}/pause", new { isPaused = true });
        // Switching a stage off records when, which the console shows.
        using (var off = await client.PutAsync($"/api/pipelines/{preview}/stages", Json(new
               {
                   type = "postPreviewCapture", modeType = "cron", cron = "0 6 * * *", timeZone = "Asia/Tashkent", isEnabled = false,
                   stage = new { batchSize = 20, walkType = "full" },
               })))
            off.IsSuccessStatusCode.Should().BeTrue(await off.Content.ReadAsStringAsync());

        var channel = await PostAsync("/api/subscriptions", new
        {
            tenantId = tenant, pipelineId = followUp, backfillModeType = "none",
            context = new Dictionary<string, string> { ["catalog"] = "fixtures" },
        });
        await PostAsync("/api/subscriptions", new
        {
            tenantId = tenant, pipelineId = preview, backfillModeType = "none", context = new Dictionary<string, string>(),
            schema = "wod.event.v1", filterKey = ConsoleFixtureFilter.FilterKey,
        });
        await PostAsync("/api/subscriptions", new
        {
            tenantId = tenant, name = "fixture-events", backfillModeType = "none", context = new Dictionary<string, string>(),
            selector = new { subjectTypes = new[] { "event" }, domains = new[] { new { key = "style-fashion" } } },
        });

        // Runs, oldest first: each status and stop reason the pages carry.
        var completed = await RunRowAsync(followUp, "post_follow_up_capture", "manual", "completed", "exhausted");
        await RunRowAsync(followUp, "post_follow_up_capture", "schedule", "partial", "page_limit");
        await RunRowAsync(followUp, "post_preview_capture", "manual", "cancelled", "cancelled");
        var processing = await RunRowAsync(followUp, "post_content_processing", "manual", "completed", "exhausted");
        await RunRowAsync(followUp, "post_content_processing", "manual", "queued", null);
        await RunRowAsync(preview, "post_preview_capture", "schedule", "running", null);
        var failed = await RunRowAsync(stopped, "post_follow_up_capture", "schedule", "failed", "source_outcome", "blocked",
            "The host refused the request.", captured: 0);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var autoOff = scope.ServiceProvider.GetRequiredService<PipelineAutoOff>();
            (await autoOff.SetAfterAsync(stopped, 1)).ValueOrThrow();
            await autoOff.AfterFailedRunAsync(stopped, CancellationToken.None);
        }

        var posts = await PostsAsync(events, listings, completed);
        await AnswersAsync(posts);
        await OutcomesAsync(events, listings, followUp, preview, failed, processing, posts);
        var (subject, merged) = await SubjectsAsync(posts.Post);
        var closed = await ClosedSubjectAsync(posts.Gone);

        foreach (var entry in catalog.Entries())
        {
            using var turned = await client.PutAsync($"/api/content-sources/catalog/{entry.Key}", Json(new { isTurnedOn = true }));
            turned.IsSuccessStatusCode.Should().BeTrue(await turned.Content.ReadAsStringAsync());
        }

        host.Services.SetContentSourceEligible(absent, isEligible: false);

        return new ConsoleSeeded(events, listings, followUp, preview, failed, posts.Post, posts.Merged, posts.Listing, posts.Failed,
            channel, subject, merged, closed);
    }

    private sealed record Posts(
        Guid Post,
        Guid Listing,
        Guid Failed,
        Guid Merged,
        Guid Duplicate,
        Guid Gone);

    private async Task<Posts> PostsAsync(
        Guid events,
        Guid listings,
        Guid run)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var broker = scope.ServiceProvider.GetRequiredService<IPostBroker>();

        async Task<Guid> SaveAsync(
            Guid source,
            Guid? runId,
            string url,
            PostEnvelope envelope)
        {
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            var capture = new Capture
            {
                ExternalKey = url, Url = url, RequestUrl = url, FinalUrl = url, HttpStatus = 200, CapturedAtUtc = host.Clock.GetUtcNow(),
                ContentType = "text/plain", Body = Encoding.UTF8.GetBytes(envelope.Text!), ContentProjection = envelope.Text!,
            };

            return (await broker.SaveCaptureAsync(source, runId, capture, envelope)).ValueOrThrow().Post.Id;
        }

        var fair = Fair("Makers show their work in the expo hall.");
        var post = await SaveAsync(events, run, $"https://{EventsHost}/fair", fair);
        await SaveAsync(events, run, $"https://{EventsHost}/fair", Fair("Makers show their work in the big expo hall."));
        var bad = await SaveAsync(events, run, $"https://{EventsHost}/talk",
            Plain(PostType.Event, "Evening talk", "A talk on weaving in the small hall."));
        var gone = await SaveAsync(events, run, $"https://{EventsHost}/closed",
            Plain(PostType.Event, "Closed market", "The market has closed."));
        var duplicate = await SaveAsync(events, null, $"https://{EventsHost}/fair-copy",
            Plain(PostType.Event, "Autumn craft fair", "Makers show their work in the big expo hall."));
        var merged = await SaveAsync(events, null, $"https://{EventsHost}/fair-old",
            Plain(PostType.Event, "Old fair page", "The page the fair had before."));
        var flat = await SaveAsync(listings, null, $"https://{ConsoleFixtureAdapter.Host}/rent/1", Flat());

        (await broker.MergeAsync(post, merged)).ValueOrThrow();

        return new Posts(post, flat, bad, merged, duplicate, gone);
    }

    private static PostMedia Image(string host, string name)
    {
        return new() { Type = MediaType.Image, Url = $"https://{host}/media/{name}.jpg", Role = "poster", Width = 800, Height = 600 };
    }

    private static PostEnvelope Plain(
        PostType type,
        string title,
        string text)
    {
        return new()
        {
            Type = type, Title = title, Text = text, Extraction = new() { NormVersion = "norm@1", RulesVersion = "rules@1" },
        };
    }

    private static PostEnvelope Fair(string text)
    {
        return Plain(PostType.Event, "Autumn craft fair", text) with
        {
            Author = new() { Name = "Fixture organiser", Handle = "fixture_organiser", Url = $"https://{EventsHost}/organiser" },
            PostedAt = new()
            {
                Value = "2026-11-01",
                PrecisionLevel = DatePrecisionLevel.Day,
                TimeZone = "Asia/Tashkent"
            },
            Language = new() { Code = "en", Script = "Latn", Confidence = 0.9 },
            Media = [Image(EventsHost, "fair-1"), Image(EventsHost, "fair-2")],
            Links = [new() { Type = PostLinkType.Ticket, Url = $"https://{EventsHost}/tickets", Text = "Tickets" }],
            Location = new()
            {
                Mentions = [new() { Type = LocationType.Venue, Text = "Expo hall" }, new() { Type = LocationType.City, Text = "Fixture city" }],
                Geo = new() { Latitude = 41.3, Longitude = 69.2 },
            },
            Prices = [new() { Amount = 10, Currency = "UZS", Raw = "10 UZS", RoleType = PriceRoleType.Ticket }],
            Dates =
            [
                new()
                {
                    RoleType = DateRoleType.Start, Value = "2026-12-05", End = "2026-12-06", PrecisionLevel = DatePrecisionLevel.Day,
                    Raw = "5-6 December",
                },
            ],
            Contacts = [new() { Type = ContactType.Handle, Value = "@fixture", Raw = "@fixture" }],
            Extraction = new() { NormVersion = "norm@1", RulesVersion = "rules@1", Ai = new() { Model = "fixture/model", PromptVersion = "1", AtUtc = DateTimeOffset.UnixEpoch } },
            SourceTags = ["fair"],
            Tags = [new() { Tag = "fair", TierLevel = ExtractionTierLevel.Rules, Version = "1" }],
            Flags = ["source_warning:photos_not_extracted", "source_warning:photos_incomplete", "source_warning:phone_reveal_required"],
            Extras = new Dictionary<string, JsonElement> { ["source"] = JsonSerializer.SerializeToElement(new { category = "fairs" }) },
        };
    }

    private static PostEnvelope Flat()
    {
        return Plain(PostType.Listing, "Two rooms by the park", "Two rooms, 500 a month, deposit 500.") with
        {
            Language = new() { Code = "en" },
            Media = [Image(ConsoleFixtureAdapter.Host, "flat-1")],
            Extraction = new() { NormVersion = "norm@1", RulesVersion = "rules@1", Ai = new() { Model = "fixture/model", PromptVersion = "1", AtUtc = DateTimeOffset.UnixEpoch } },
            Extras = new Dictionary<string, JsonElement>
            {
                ["listing"] = new ListingProjection
                {
                    Property = new(ListingPropertyType.Apartment, ListingMarketSegmentType.Resale, ListingConstructionType.Brick,
                        new(2018, 2020, ListingBuildYearRoleType.Built), ListingFinishingType.Finished, ListingRenovationType.Euro),
                    Unit = new(2, 3, 5, 50, 30, 10, 100, 3, ListingBathroomArrangementType.Combined, 1, ListingFurnishingType.Furnished,
                        ListingLayoutType.Studio, ListingRoomConnectivityType.Separate),
                    Offers = [new(ListingTransactionType.Rent, ListingPeriodType.Month, new(500, "USD", "500", 450, 550), new(600, "USD"), true, false)],
                    Place = new("Fixture city", "Fixture district", "1 Fixture street", 41.3m, 69.2m),
                    Features = [new("balcony", ListingFeatureScopeType.Unit, true)],
                    Publisher = new(ListingAccountClassType.Business, true),
                    Mapping = new("fixture.listing", "fixture", "1"),
                    UnknownValues = [new("unit.layout", "layout", "other", "unmapped")],
                    QualityFlags = ["price-unstated"],
                }.ToJson(),
            },
        };
    }

    /// <summary>Runs the real tagging and extraction for their attempts, then writes the answers the pages show.</summary>
    private async Task AnswersAsync(Posts posts)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var tags = scope.ServiceProvider.GetRequiredService<IPostTagsBroker>();
        var extraction = scope.ServiceProvider.GetRequiredService<IPostExtractionBroker>();

        caller.Enqueue(ScriptedAiModelCaller.Answer(TagsAnswer()), ScriptedAiModelCaller.Answer(EventAnswer()));
        (await tags.RunAsync(posts.Post)).ValueOrThrow();
        (await extraction.RunAsync(posts.Post)).ValueOrThrow();
        // The second post's extraction is refused, so one processed post carries a failed pass and its attempt.
        caller.Enqueue(ScriptedAiModelCaller.Answer(TagsAnswer()), ScriptedAiModelCaller.Error(AiErrorKind.RateLimited));
        (await tags.RunAsync(posts.Failed)).ValueOrThrow();
        await extraction.RunAsync(posts.Failed);

        const string flags = """[{"field":"topics","reason":"unsure","proposed":"crafts"}]""";
        await SqlAsync("""
            UPDATE scfd.post_tags SET flags=@flags::jsonb WHERE post_id=@post;
            UPDATE scfd.post_extractions SET flags=@flags::jsonb, role='announcement', answer=@answer::jsonb WHERE post_id=@post
            """, ("post", posts.Post), ("flags", flags), ("answer", JsonSerializer.Serialize(new
        {
            name = new { en = "Autumn craft fair", original = "Autumn craft fair" },
            editionLabel = "2026",
            occurrences = new[] { new { starts = "2026-12-05", ends = "2026-12-06", precisionLevel = "day", certaintyType = "stated", evidence = "5-6 December" } },
            place = new { venue = "Expo hall", city = "Fixture city", country = "Uzbekistan" },
            formatType = "fair",
            accessType = "ticketed",
            prices = new[] { new { amount = 10, currency = "UZS", label = "Entry", evidence = "10 UZS" } },
            status = "scheduled",
            languages = new[] { new { code = "en", evidence = "Makers" } },
            registration = new { opens = new { value = "2026-11-01", evidence = "from November" }, deadline = new { value = "2026-11-30", evidence = "until December" } },
            fieldEvidence = new { name = "craft fair", place = "expo hall", formatType = "fair", accessType = "tickets", status = "scheduled" },
        })));

        await SqlAsync($$"""
            INSERT INTO scfd.post_tags(post_id,content_hash,revision,prompt_version,prompt_hash,model,subject_type,domains,topics,about,
                timeframe_type,confidence,title_en,flags,status,created_at)
            SELECT p.id,{{ContentHash}},p.revision,1,'rule:fixture','fixture/model','listing',
                '[{"node":"style-fashion","primary":true}]'::jsonb,ARRAY['rent']::text[],'a flat to rent','ongoing',0.8,'Two rooms by the park',
                @flags::jsonb,'done',@now
            FROM scfd.posts p WHERE p.id=@flat;
            INSERT INTO scfd.post_extractions(post_id,content_hash,use_case,revision,prompt_version,model,role,answer,flags,status,created_at,updated_at)
            SELECT p.id,{{ContentHash}},'extract-listing',p.revision,1,'fixture/model','announcement',@answer::jsonb,@flags::jsonb,'done',@now,@now
            FROM scfd.posts p WHERE p.id=@flat;
            INSERT INTO scfd.post_tags(post_id,content_hash,revision,subject_type,domains,timeframe_type,flags,status,created_at)
            SELECT p.id,{{ContentHash}},p.revision,'event','[]'::jsonb,'past','[]'::jsonb,'done',@now FROM scfd.posts p WHERE p.id=@gone
            """, ("flat", posts.Listing), ("gone", posts.Gone), ("flags", flags), ("now", host.Clock.GetUtcNow()),
            ("answer", JsonSerializer.Serialize(new
            {
                offerType = "rent",
                propertyType = "apartment",
                space = new { useType = "commercial", level = "basement", commercialType = "food-service", levelEvidence = "basement" },
                price = new { amount = 500, currencyType = "usd", periodType = "month", basisType = "per-square-meter", evidence = "500 a month" },
                item = new { rooms = 2, areaM2 = new { total = 50 }, floor = 3, floors = 5 },
                location = new { district = "Fixture district", city = "Fixture city" },
                rentalTerms = new { deposit = new { status = "present", claims = new[] { new { value = new { amount = 500, currencyType = "usd" }, evidence = "deposit 500" } } } },
            })));
    }

    /// <summary>Writes what a worker would: links checked, work claimed, a refused host, discoveries, processing.</summary>
    private async Task OutcomesAsync(
        Guid events,
        Guid listings,
        Guid followUp,
        Guid preview,
        Guid failed,
        Guid processing,
        Posts posts)
    {
        var now = host.Clock.GetUtcNow();
        await SqlAsync("""
            UPDATE scfd.posts SET status='gone' WHERE id=@gone;
            UPDATE scfd.post_links SET status='gone',gone_at=@now WHERE post_id=@gone;
            INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url,file_id)
            VALUES(gen_random_uuid(),@events,'favicon','https://events.example.test/',gen_random_uuid()),
                  (gen_random_uuid(),@events,'image','https://events.example.test/media/fair-1.jpg',gen_random_uuid());
            INSERT INTO scfd.source_assets(id,content_source_id,kind,origin_url,outcome)
            VALUES(gen_random_uuid(),@events,'image','https://events.example.test/media/fair-2.jpg','failed');
            UPDATE scfd.link_schedule s SET last_checked_at=@now,last_seen_at=@now,last_outcome='Present',check_count=1,next_check_at=@later
                FROM scfd.post_links l WHERE l.id=s.link_id AND l.post_id=@post;
            INSERT INTO scfd.link_check_log(id,link_id,checked_at,method,outcome,http_status,run_id)
                SELECT gen_random_uuid(),id,@now,'direct_fetch','Present',200,@processing FROM scfd.post_links WHERE post_id=@post;
            INSERT INTO scfd.post_duplicates(link_id,reference_link_id,match,similarity,matched_at)
                SELECT d.id,f.id,'exact',1,@now FROM scfd.post_links d, scfd.post_links f
                WHERE d.post_id=@duplicate AND f.post_id=@post AND f.url LIKE '%/fair';
            UPDATE scfd.schedules SET next_due_at=@later WHERE pipeline_id=@followUp;
            INSERT INTO scfd.processing_results(capture_id,processor,link_id,run_id,next_ready_at,processed_at,result)
                SELECT latest_capture_id,'fixture',id,@processing,@now,@now,'{"words":9}'::jsonb
                FROM scfd.post_links WHERE post_id=@post AND url LIKE '%/fair'
            """, ("gone", posts.Gone), ("events", events), ("post", posts.Post), ("duplicate", posts.Duplicate), ("followUp", followUp),
            ("processing", processing), ("now", now), ("later", now.AddHours(1)));

        var item = Guid.NewGuid();
        // The failed run was asked for a category's listing, which its host refused.
        await SqlAsync("""
            INSERT INTO scfd.content_source_categories(id,content_source_id,content_source_key,external_key,route,created_at,updated_at)
                SELECT gen_random_uuid(),id,key,'archive','/archive',@now,@now FROM scfd.content_sources WHERE id=@events;
            UPDATE scfd.runs SET frozen=@frozen::jsonb WHERE id=@run;
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,host_key,step,lane,target,due_at,not_before,created_at,state,attempts,
                    outcome,finished_at,section_url)
                VALUES(@item,@run,(SELECT pipeline_id FROM scfd.runs WHERE id=@run),'events.example.test','detail','default',
                    'https://events.example.test/archive/1',@now,@now,@now,'failed',1,'blocked',@later,@section);
            INSERT INTO scfd.step_attempts(run_id,work_item_id,attempt,started_at,finished_at,outcome,message,retry_at,http_status,discovered,
                    operations,observed_category_path)
                VALUES(@run,@item,1,@now,@later,'blocked','The host refused the request.',@later,403,1,@operations::jsonb,'/archive/fairs');
            INSERT INTO scfd.host_state(host_key,min_delay_ms,next_allowed_at,updated_at,paused_until,pause_reason,consecutive_failures,
                    pause_challenge_type)
                VALUES('events.example.test',2000,@now,@now,@later,'blocked',3,'JsInterstitial')
                ON CONFLICT(host_key) DO UPDATE SET paused_until=excluded.paused_until,pause_reason=excluded.pause_reason,
                    consecutive_failures=excluded.consecutive_failures,pause_challenge_type=excluded.pause_challenge_type;
            INSERT INTO scfd.host_lane(host_key,lane,paused_until,consecutive_failures,last_challenge_type,updated_at)
                VALUES('events.example.test','default',@later,3,'JsInterstitial',@now)
                ON CONFLICT(host_key,lane) DO UPDATE SET paused_until=excluded.paused_until,
                    consecutive_failures=excluded.consecutive_failures,last_challenge_type=excluded.last_challenge_type
            """, ("run", failed), ("item", item), ("now", now), ("later", now.AddHours(1)), ("events", events),
            ("section", $"https://{EventsHost}/archive"),
            ("frozen", JsonSerializer.Serialize(new
            {
                selection = new { externalCategoryKey = "archive" }, sectionUrl = $"https://{EventsHost}/archive",
            })),
            ("operations", JsonSerializer.Serialize(new[]
        {
            new
            {
                key = "detail", startedAtUtc = now, finishedAtUtc = now.AddSeconds(1),
                result = new { status = "failed", input = 1, output = 0, message = "The host refused the request.", httpStatus = 403 },
            },
        })));

        foreach (var (state, postId) in new (string, Guid?)[] { ("pending", null), ("captured", posts.Listing), ("failed", null), ("gone", null) })
        {
            await SqlAsync("""
                WITH found AS (
                    INSERT INTO scfd.discoveries(id,content_source_id,external_key,url,title,published_at,native_fields,
                        first_seen_at,last_seen_at,next_detail_at,detail_state,link_id)
                    VALUES(gen_random_uuid(),@source,@url,@url,'Two rooms by the park',@now,'{"price":"500"}'::jsonb,@now,@now,@now,@state,
                        (SELECT id FROM scfd.post_links WHERE post_id=@post))
                    RETURNING id)
                INSERT INTO scfd.discovery_scopes(pipeline_id,discovery_id,catalog_url,first_seen_at,last_seen_at)
                    SELECT @pipeline,id,@catalog,@now,@now FROM found
                """, ("source", listings), ("url", $"https://{ConsoleFixtureAdapter.Host}/rent/{state}"), ("now", now), ("state", state),
                ("post", postId ?? Guid.Empty), ("pipeline", preview), ("catalog", ConsoleFixtureAdapter.Section));
        }
    }

    private async Task<(Guid Subject, Guid Merged)> SubjectsAsync(Guid post)
    {
        Guid subject = Guid.NewGuid(), merged = Guid.NewGuid(), held = Guid.NewGuid(), next = Guid.NewGuid();
        var occurrence = JsonSerializer.Serialize(new
        {
            id = held, label = "2026", starts = "2026-12-05", ends = "2026-12-06", precisionLevel = "day", certaintyType = "stated",
            isPredicted = false, status = "scheduled", place = new { venue = "Expo hall", city = "Fixture city", country = "Uzbekistan" },
        });
        await SqlAsync("""
            INSERT INTO scfd.subjects(id,subject_type,name,name_key,primary_domain,cadence_type,first_seen_at,last_seen_at,created_at,updated_at)
                VALUES(@subject,'event','Autumn craft fair','autumn craft fair','style-fashion','annual',@now,@now,@now,@now),
                      (@merged,'event','Craft fair','craft fair','style-fashion','annual',@now,@now,@now,@now);
            UPDATE scfd.subjects SET merged_into=@subject WHERE id=@merged;
            INSERT INTO scfd.subject_occurrences(id,subject_id,label,starts,ends,precision_level,certainty_type,is_predicted,status,place,created_at,updated_at)
                VALUES(@held,@subject,'2026','2026-12-05','2026-12-06','day','stated',false,'scheduled',
                        '{"venue":"Expo hall","city":"Fixture city","country":"Uzbekistan"}',@now,@now),
                      (@next,@subject,'2027','2027-12-05','2027-12-06','day','estimated',true,'scheduled',NULL,@now,@now);
            INSERT INTO scfd.subject_relations(post_id,subject_id,content_hash,use_case,occurrence_id,role_type,confidence,updates,created_at,updated_at)
                VALUES(@post,@subject,sha256('seed'),'extract-event',@held,'update',1,ARRAY['dates'],@now,@now);
            INSERT INTO scfd.subject_events(event_id,subject_id,subject_type,domain,type,occurrence_id,post_id,occurred_at,payload)
                VALUES(gen_random_uuid(),@subject,'event','style-fashion','occurrence.added',@held,@post,@now,
                    jsonb_build_object('name','Autumn craft fair','status','active','cadenceType','annual','occurrence',@occurrence::jsonb,
                        'previous',@occurrence::jsonb,'updates',jsonb_build_array('dates'),'relatedSubjectId',@merged,
                        'replacesOccurrenceId',@next))
            """, ("subject", subject), ("merged", merged), ("held", held), ("next", next), ("post", post), ("occurrence", occurrence),
            ("now", host.Clock.GetUtcNow()));

        return (subject, merged);
    }

    /// <summary>A subject whose one post is gone from its source.</summary>
    private async Task<Guid> ClosedSubjectAsync(Guid gone)
    {
        var subject = Guid.NewGuid();
        await SqlAsync("""
            INSERT INTO scfd.subjects(id,subject_type,name,name_key,primary_domain,first_seen_at,last_seen_at,created_at,updated_at)
                VALUES(@subject,'event','Closed craft fair','closed craft fair','style-fashion',@now,@now,@now,@now);
            INSERT INTO scfd.subject_relations(post_id,subject_id,content_hash,use_case,role_type,confidence,created_at,updated_at)
                VALUES(@post,@subject,sha256('closed'),'extract-event','announcement',1,@now,@now)
            """, ("subject", subject), ("post", gone), ("now", host.Clock.GetUtcNow()));

        return subject;
    }

    private async Task<Guid> PipelineAsync(
        Guid source,
        string name,
        string? url,
        params object[] schedules)
    {
        return await PostAsync("/api/pipelines", new
        {
            contentSourceId = source, name, schedules, scope = url is null ? null : new { url, isRestrictedToPath = true },
            limits = new { maxPages = 3, pageSize = 20, maxItems = 100 },
        });
    }

    private async Task<Guid> RunRowAsync(
        Guid pipeline,
        string type,
        string trigger,
        string status,
        string? reason,
        string? outcome = null,
        string? message = null,
        int captured = 2)
    {
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var id = Guid.NewGuid();
        var now = host.Clock.GetUtcNow();
        await SqlAsync("""
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,started_at,finished_at,status,
                completion_reason_type,fetch_outcome_type,message,discovered,captured,unchanged,failed,pages,requests,bytes,new_posts)
            VALUES(@id,@pipeline,@type,@trigger,@now,@now,@started,@finished,@status,@reason,@outcome,@message,3,@captured,@captured/2,0,3,4,2048,@captured)
            """, ("id", id), ("pipeline", pipeline), ("type", type), ("trigger", trigger), ("now", now),
            ("started", status == "queued" ? null : now), ("finished", status is "queued" or "running" ? null : now),
            ("status", status), ("reason", reason), ("outcome", outcome), ("message", message), ("captured", captured));

        return id;
    }

    private async Task SqlAsync(string sql, params (string Name, object? Value)[] values)
    {
        await using var command = database.CreateCommand(sql);
        foreach (var (name, value) in values)
        {
            // An untyped text parameter lets the server read a null as the column's own type.
            command.Parameters.Add(value is null
                ? new NpgsqlParameter(name, NpgsqlTypes.NpgsqlDbType.Unknown) { Value = DBNull.Value }
                : new NpgsqlParameter(name, value));
        }

        await command.ExecuteNonQueryAsync();
    }

    private async Task<Guid> PostAsync(string path, object body)
    {
        using var response = await client.PostAsync(path, Json(body));
        var content = await response.Content.ReadAsStringAsync();

        response.IsSuccessStatusCode.Should().BeTrue($"{path}: {content}");
        using var json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("data").GetProperty("id").GetGuid();
    }

    private static StringContent Json(object body)
    {
        return new(JsonSerializer.Serialize(body, new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull }),
            Encoding.UTF8, "application/json");
    }

    private async Task RegisterPromptsAsync()
    {
        await using var scope = host.Services.CreateAsyncScope();
        var prompts = scope.ServiceProvider.GetRequiredService<IPromptsBroker>();
        foreach (var (useCase, schema, system) in new[]
                 {
                     (PostTagsConstants.UseCase, PostTagsDefinition.OutputSchema, "Tag the post.\n{{taxonomy}}"),
                     (PostExtractionConstants.EventUseCase, PostExtractionDefinitions.EventSchema, "Extract the event."),
                 })
        {
            (await prompts.PutUseCaseAsync(new UseCaseModel { Key = useCase, PromptMode = PromptMode.Versioned, OutputSchema = schema, KeepOutputs = true }))
                .ValueOrThrow();
            (await prompts.SavePromptAsync(new PromptDraft
            {
                UseCase = useCase, SystemTemplate = system, UserTemplate = "{{title}}\n{{text}}", By = "console-pages",
            })).ValueOrThrow();
        }
    }

    private static string TagsAnswer()
    {
        return JsonSerializer.Serialize(new
        {
            subjectType = "event", domains = new[] { new { node = "style-fashion", primary = true } }, topics = new[] { "fashion-week" },
            about = "a craft fair", timeframeType = "upcoming", items = 1, language = "en", confidence = 0.9, titleEn = "Autumn craft fair",
            flags = Array.Empty<object>(),
        });
    }

    private static string EventAnswer()
    {
        return JsonSerializer.Serialize(new
        {
            name = new { en = "Autumn craft fair", original = "Autumn craft fair" },
            editionLabel = (string?)null,
            occurrences = new[] { new { starts = "2026-12", ends = (string?)null, precisionLevel = "month", certaintyType = "estimated", evidence = "in December" } },
            place = new { venue = (string?)null, city = "Tashkent", country = "Uzbekistan" },
            organizer = (string?)null,
            formatType = "runway",
            accessType = "unknown",
            prices = Array.Empty<object>(),
            registration = new { opens = (object?)null, deadline = (object?)null, link = (string?)null },
            participation = new[] { "visitor" },
            status = "scheduled",
            relation = new { roleType = "announcement", changes = Array.Empty<string>(), status = (string?)null },
            fashion = new { segments = new[] { "apparel" }, garmentCategories = Array.Empty<string>(), exhibitorProfile = new[] { "designers" }, audienceType = "mixed" },
            flags = Array.Empty<object>(),
        });
    }
}
