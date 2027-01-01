using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using AwesomeAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Identity.ApiKeys;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace Scfd.Tests.E2E.Contract;

/// <summary>Renders SCFD's golden <c>wod.post.v1</c> pull pages through the real host and pins them.</summary>
public sealed class PostContractPagesTests
{
    private const string WriteSwitch = "SCFD_WRITE_CONTRACT";
    private const string Schema = PostEnvelopeConstants.Schema;
    private const string Notice = "The spring craft market opens on Saturday in the old city garden, with forty makers and a workshop for children.";
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Pages_ShouldEqualTheCheckedInContract()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("post-contract");
        await using var host = ScfdApiFixture.CreateHost(database, startAt: Start);
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(ApiKeyAuthenticationDefaults.HeaderName, ScfdApiFixture.OperatorKey);
        await using var scope = host.Services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        var wire = host.Services.GetRequiredService<IOptions<JsonOptions>>().Value.JsonSerializerOptions;
        var normalizer = new ContractNormalizer(wire, hasSelectorItemIds: false);
        var files = new List<ContractFile>();
        var events = new List<JsonElement>();

        DateTimeOffset Tick()
        {
            host.Clock.Advance(TimeSpan.FromMinutes(1));
            return host.Clock.GetUtcNow();
        }

        // The subscription every page comes from: one pipeline's channel with no filter, live from now on.
        var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = "post-contract", Name = "Post contract" })).ValueOrThrow().Id;
        var declarer = new HostSourceDeclarer(host.Services);
        var source = (await declarer.DeclareSiteAsync("board.example.test")).Id;
        var mirror = (await declarer.DeclareSiteAsync("mirror.example.test")).Id;
        var pipeline = (await registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source,
            Schedules = [new ScheduleDeclaration { Type = WorkType.Check, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(6) }],
        })).ValueOrThrow().Id;
        Tick();
        var subscription = (await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = tenant, PipelineId = pipeline, Schema = Schema, BackfillModeType = BackfillModeType.None,
            Context = new Dictionary<string, string> { ["catalog"] = "example" },
        })).ValueOrThrow().Id;
        string? cursor = null;

        async Task<PostModel> SaveAsync(
            Guid contentSource,
            string site,
            string key,
            PostEnvelope envelope,
            string? origin = null)
        {
            return (await posts.SaveCaptureAsync(contentSource, null, Page(site, key, envelope, Tick(), origin), envelope)).ValueOrThrow().Post;
        }

        async Task AddPageAsync(string name, params string[] types)
        {
            for (var attempt = 0; ; attempt++)
            {
                // A row is readable once no older transaction runs on the shared server, so a page may lag its writes.
                using var response = await client.GetAsync($"/api/subscriptions/{subscription}/events" + (cursor is null ? "" : "?cursor=" + Uri.EscapeDataString(cursor)));
                var bytes = await response.Content.ReadAsByteArrayAsync();

                response.StatusCode.Should().Be(HttpStatusCode.OK, Encoding.UTF8.GetString(bytes));

                using var json = JsonDocument.Parse(bytes);
                var page = json.RootElement.GetProperty("data").Clone();
                JsonElement[] items = [.. page.GetProperty("data").EnumerateArray()];

                if (items.Length < types.Length && attempt < 600)
                {
                    await Task.Delay(100);
                    continue;
                }

                items.Select(item => item.GetProperty("type").GetString()).Should().Equal(types, name);
                cursor = page.GetProperty("next").GetString();
                events.AddRange(items);
                files.Add(new($"../{Schema}/{name}.json", types, normalizer.Normalize(bytes)));

                return;
            }
        }

        // 01: the least a post says: a title and a text.
        await SaveAsync(source, "board", "plain", Envelope(PostType.Discussion, "Lost keys", "Keys with a blue ring were found near the old fountain."));
        await AddPageAsync("01-plain", "post.new");

        // 02: its page answers 410 to a check run, so the post is gone.
        (await posts.ObserveLinkAsync(source, new LinkObservation
        {
            ExternalKey = "plain", SignalType = LinkSignalType.StrongNegative, Reason = "direct_410", HttpStatus = 410,
        }, await AddCheckRunAsync(database, pipeline, Tick()))).ValueOrThrow().Status.Should().Be(PostStatus.Gone);
        await AddPageAsync("02-gone", "link.state");

        // 03: one post on two sites, with two media, links of its own, an author and counters.
        var notice = Envelope(PostType.News, "Spring craft market", Notice) with
        {
            Author = new PostAuthor { Name = "Example makers", Handle = "@example_makers", Url = "https://board.example.test/makers" },
            PostedAt = new PostTimestamp { Value = "2026-11-30T10:00:00+05:00", PrecisionLevel = DatePrecisionLevel.Second, TimeZone = "Asia/Tashkent" },
            Language = new PostLanguage { Code = "en", Script = "Latn", Confidence = 0.9 },
            Media =
            [
                new PostMedia { Type = MediaType.Image, Url = "https://board.example.test/media/poster.jpg", FileRef = "files/poster", Hash = "a1b2", Width = 1280, Height = 720, Role = "cover" },
                new PostMedia { Type = MediaType.Video, Url = "https://board.example.test/media/tour.mp4" },
            ],
            Links =
            [
                new PostLink { Url = "https://tickets.example.test/market", Type = PostLinkType.Ticket, Text = "Tickets" },
                new PostLink { Url = "https://maps.example.test/garden", Type = PostLinkType.Map },
            ],
            Engagement = new PostEngagement { Views = 120, Reactions = 14, Comments = 3, Shares = 2, AtUtc = Start },
            SourceTags = ["Markets", "City"],
        };
        await SaveAsync(source, "board", "market", notice, "urn:notice:market");
        (await SaveAsync(mirror, "mirror", "market-copy", notice, "urn:notice:market")).Links.Should().HaveCount(2);
        await AddPageAsync("03-links-and-media", "post.new", "post.changed");

        // 04: an ad with its price, contacts, the site's own fields and the listing projection.
        await SaveAsync(source, "board", "flat", Envelope(PostType.Listing, "2-room flat for rent", "A bright flat near the park. 500 USD a month, negotiable.") with
        {
            Prices = [new PostPrice { Amount = 500, Min = 450, Max = 550, Currency = "USD", Per = "month", IsNegotiable = true, Raw = "500 USD a month" }],
            Contacts = [new PostContact { Type = ContactType.Phone, Value = "+998710000000", Raw = "+998 71 000 00 00" }],
            Extras = new Dictionary<string, JsonElement>
            {
                ["source"] = JsonSerializer.SerializeToElement(new { schema = "example.ad.v1", fields = new { rooms = "2" } }),
                ["listing"] = Listing().ToJson(),
            },
            Flags = ["price-checked"],
        });
        await AddPageAsync("04-priced-ad", "post.new");

        // 05: an event with a model's tags, dates, a place and the stamp of the model that read it.
        var show = await SaveAsync(source, "board", "show", Envelope(PostType.Event, "Young designers show", "Designers show their collections on 5 December.") with
        {
            FormatType = "runway",
            Dates =
            [
                new PostDate { RoleType = DateRoleType.Start, Value = "2026-12-05T19:00:00+05:00", End = "2026-12-05T21:00:00+05:00", PrecisionLevel = DatePrecisionLevel.Second, Raw = "5 December, 19:00", IsYearInferred = true, CertaintyType = DateCertaintyType.Stated },
                new PostDate { RoleType = DateRoleType.Deadline, Value = "2026-12-03", PrecisionLevel = DatePrecisionLevel.Day, Status = CallStatus.Open },
            ],
            Location = new PostLocation
            {
                Mentions = [new LocationMention { Text = "Example hall", Type = LocationType.Venue, Geo = new GeoPoint { Latitude = 41.31, Longitude = 69.28 } }, new LocationMention { Text = "Tashkent", Type = LocationType.City }],
                Geo = new GeoPoint { Latitude = 41.31, Longitude = 69.28 },
            },
            Tags =
            [
                new PostTag { Tag = "type:event", TierLevel = ExtractionTierLevel.SmallModel, Version = "post-tags@3", Score = 0.9 },
                new PostTag { Tag = "domain:style-fashion", TierLevel = ExtractionTierLevel.SmallModel, Version = "post-tags@3" },
            ],
            FieldSources = new Dictionary<string, FieldSource> { ["dates"] = new() { TierLevel = ExtractionTierLevel.Rules, Rule = "dates@1" } },
            Extraction = new ExtractionStamp
            {
                NormVersion = "norm@1", RulesVersion = "rules@1", TiersRun = [ExtractionTierLevel.Deterministic, ExtractionTierLevel.SmallModel],
                Ai = new AiStamp { Model = "example/model", PromptVersion = "3", AtUtc = Start, Tokens = 640 },
            },
        });
        await AddPageAsync("05-tagged-event", "post.new");

        // 06: a second notice of the show, merged into it.
        var second = await SaveAsync(source, "board", "show-again", Envelope(PostType.Event, "Designers on stage", "The same evening, told by another desk."));
        Tick();
        (await posts.MergeAsync(show.Id, second.Id)).ValueOrThrow();
        await AddPageAsync("06-merged", "post.new", "post.merged", "post.changed");

        // A member that no page shows could be renamed or dropped unnoticed, and a new one could arrive so.
        Unshown(wire, typeof(DeliveryEvent), events, "").Should().Equal(["match"], "only a selector's events carry it, and wod.event.v1/selector/ pins it");
        JsonElement[] payloads = [.. events.Select(item => item.GetProperty("data"))];
        Unshown(wire, typeof(PostModel), payloads, "").Should().BeEmpty("a page shows every member of the post: give a new one a value here, then record the pages");
        Unshown(wire, typeof(ListingProjection), [.. payloads.Select(post => post.GetProperty("base").GetProperty("extras")).Where(extras => extras.TryGetProperty("listing", out _)).Select(extras => extras.GetProperty("listing"))], "")
            .Should().BeEmpty("the ad's page shows every member of extras.listing");

        bool isWriting = Environment.GetEnvironmentVariable(WriteSwitch) == "1";
        if (isWriting)
            Directory.CreateDirectory(Path.Combine(SelectorFolder.Locate(), "..", "..", Schema));
        ContractFolder.WriteOrVerify(files, isWriting);
    }

    /// <summary>Lists, by path, the members of a wire type that no shown value gives a value to.</summary>
    private static IEnumerable<string> Unshown(
        JsonSerializerOptions wire,
        Type type,
        IReadOnlyList<JsonElement> shown,
        string path)
    {
        var info = wire.GetTypeInfo(Nullable.GetUnderlyingType(type) ?? type);

        return info.Kind switch
        {
            JsonTypeInfoKind.Object => info.Properties.SelectMany(property =>
            {
                JsonElement[] values = [.. shown.SelectMany(item => item.EnumerateObject()).Where(member => member.Name == property.Name && member.Value.ValueKind != JsonValueKind.Null).Select(member => member.Value)];

                return values.Length == 0 ? [path + property.Name] : Unshown(wire, property.PropertyType, values, $"{path}{property.Name}.");
            }),
            JsonTypeInfoKind.Enumerable => Unshown(wire, info.ElementType!, [.. shown.SelectMany(item => item.EnumerateArray())], path),
            JsonTypeInfoKind.Dictionary => Unshown(wire, info.ElementType!, [.. shown.SelectMany(item => item.EnumerateObject()).Select(member => member.Value)], path),
            _ => [],
        };
    }

    private static PostEnvelope Envelope(
        PostType type,
        string title,
        string text)
    {
        return new()
        {
            Type = type, Title = title, Text = text, Extraction = new ExtractionStamp { NormVersion = "norm@1", RulesVersion = "rules@1" },
        };
    }

    private static Capture Page(
        string site,
        string key,
        PostEnvelope envelope,
        DateTimeOffset at,
        string? origin)
    {
        string url = $"https://{site}.example.test/{key}";
        string projection = $"{envelope.Title}\n{envelope.Text}";
        return new Capture
        {
            ExternalKey = key, Url = url, RequestUrl = url, FinalUrl = url, OriginKey = origin, HttpStatus = 200, ContentType = "text/html",
            CapturedAtUtc = at, Body = Encoding.UTF8.GetBytes(projection), ContentProjection = projection,
        };
    }

    private static ListingProjection Listing()
    {
        return new()
        {
            Property = new ListingProperty(ListingPropertyType.Apartment, Enum.GetValues<ListingMarketSegmentType>()[0], Enum.GetValues<ListingConstructionType>()[0],
                new ListingBuildYear(2015, 2016, Enum.GetValues<ListingBuildYearRoleType>()[0]), Enum.GetValues<ListingFinishingType>()[0], Enum.GetValues<ListingRenovationType>()[0]),
            Unit = new ListingUnit(2, 3, 9, 54.5m, 38, 9, 1, 2.8m, Enum.GetValues<ListingBathroomArrangementType>()[0], 1, Enum.GetValues<ListingFurnishingType>()[0],
                Enum.GetValues<ListingLayoutType>()[0], Enum.GetValues<ListingRoomConnectivityType>()[0]),
            Offers = [new ListingOffer(ListingTransactionType.Rent, ListingPeriodType.Month, new ListingMoney(500, "USD", "500 USD a month", 450, 550), new ListingMoney(520, "USD", "520 USD a month", 470, 570), IsNegotiable: true, HasCommission: false)],
            Place = new ListingPlace("Tashkent", "Example district", "Example street, 1", 41.31m, 69.28m),
            Features = [new ListingFeature("air-conditioner", Enum.GetValues<ListingFeatureScopeType>()[0], IsPresent: true)],
            Publisher = new ListingPublisher(Enum.GetValues<ListingAccountClassType>()[0], IsVerified: true),
            Mapping = new ListingMapping("example.ad.v1", "example@1", "housing-listing@1"),
            Evidence = [new ListingEvidence("unit.rooms", "fields.rooms", "2", "field")],
            UnknownValues = [new ListingUnknownValue("property.type", "fields.kind", "loft", "not-listed")],
            QualityFlags = ["price-range"],
        };
    }

    /// <summary>Stores a finished check run of the pipeline, as a worker leaves it.</summary>
    private static async Task<Guid> AddCheckRunAsync(
        string database,
        Guid pipeline,
        DateTimeOffset at)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("""
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,status,frozen)
            VALUES(uuidv7(),@pipeline,'check','manual',@at,@at,'completed','{}') RETURNING id
            """, connection);
        command.Parameters.AddWithValue("pipeline", pipeline);
        command.Parameters.AddWithValue("at", at);

        return (Guid)(await command.ExecuteScalarAsync())!;
    }
}
