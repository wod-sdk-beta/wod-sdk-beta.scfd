using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.PostExtraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using WoD.Sdk.Beta.Be.Testing.Enums;
using Capture = WoD.Sdk.Beta.Be.Scfd.Collection.Readers.Capture;

namespace Scfd.Tests.Migrations;

/// <summary>Documents with member names older than v0.4.1, renamed by 106, read by the app and rolled back.</summary>
/// <remarks>A fixture writes both names of a member as <c>old|new</c>.</remarks>
public sealed partial class StoredMemberNameTests : IAsyncLifetime
{
    private const string Migration = "106-stored-member-names";
    private const int Before = 105;
    private static IEnumerable<string> Applied => ScfdTestMigrations.Names.Skip(Before);

    private TestDatabase connectionString = null!;
    private ServiceProvider services = null!;

    private IMigrationRunnerService Runner =>
        services.GetRequiredService<IMigrationSetRegistry>().GetRunner(ScfdModuleConstants.MigrationSetName);

    public async Task InitializeAsync()
    {
        connectionString = (await PostgresServer.SharedAsync()).NewDatabase("stored_member_names");
        var collection = new ServiceCollection().AddLogging();
        collection.AddScfd().Configure(options => options.ConnectionString = connectionString);
        collection.AddFakeFiles();
        collection.Configure<MigrationOptions>(ScfdModuleConstants.MigrationSetName, options => options.AllowRollback = true);
        collection.AddScfdReaders().BindEveryGenericReader().AddScfdExtraction().AddScfdPosts().AddScfdDelivery().AddScfdContentSources();
        collection.AddScfdFetching();
        collection.AddScfdEngine();
        collection.AddScfdSubjectReads();
        services = collection.BuildServiceProvider();
        await services.MigrateScfdOnStartupAsync("test");
    }

    public async Task DisposeAsync()
    {
        await services.DisposeAsync();
        await connectionString.DisposeAsync();
    }

    [Fact]
    public async Task JsonColumns_ShouldAllBeInTheStoredMemberSnapshot()
    {
        var columns = await RowsAsync("""
            SELECT c.relname || '.' || a.attname FROM pg_attribute a JOIN pg_class c ON c.oid = a.attrelid
            WHERE c.relnamespace = 'scfd'::regnamespace AND c.relkind IN ('r', 'p') AND NOT c.relispartition
                AND a.atttypid IN ('json'::regtype, 'jsonb'::regtype) AND NOT a.attisdropped
            """);
        var listed = SnapshotFile.Parse(SnapshotFile.ReadLines("Snapshots/stored-members.txt")).Select(line => line.Split(':', ' ')[0]).ToHashSet();

        columns.Should().NotBeEmpty();
        columns.Except(listed).Should().BeEmpty(
            "StoredDocuments.cs in Scfd.Tests.Architecture names what a jsonb column holds, so that renaming a member asks for a migration");
    }

    [Fact]
    public async Task ApplyPending_ShouldRenameEveryStoredMember_AndRollbackShouldRestoreOnlyWhatItChanged()
    {
        (await Runner.RollbackAsync(targetOrdinal: Before, CancellationToken.None)).ValueOrThrow().Should().Equal(Applied.Reverse());
        await SeedDocumentsAsync();
        var (old, renamed) = (await StoredFormAsync(Documents.Select(document => document.Old)), await StoredFormAsync(Documents.Select(document => document.New)));
        (await DocumentsAsync()).Should().Equal(old);

        (await Runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(Applied);

        (await DocumentsAsync()).Should().Equal(renamed);
        var touched = Documents.Index().Where(row => row.Item.Old != row.Item.New).ToList();
        (await RowsAsync($"SELECT target || ' ' || row_id FROM scfd.stored_member_rewrites WHERE target <> '{Revisions}'")).Should()
            .BeEquivalentTo(touched.Select(row => $"{row.Item.Target} {Id(row.Index)}"), "one record holds a document");
        (await RowsAsync($"SELECT row_id::text FROM scfd.stored_member_rewrites WHERE target <> '{Revisions}' AND original IS NOT NULL"))
            .Should().BeEquivalentTo(touched.Where(row => row.Item.IsKeptWhole).Select(row => Id(row.Index)), "any other document renames back");
        (await RowsAsync(PriceHash)).Should().Equal(["true"], "the revision's hash follows the names it hashes");
        (await RevisionFieldsAsync()).Should().Equal("2 {formatType,type,text}", "3 {type,type}", "4 {title}");
        (await RowsAsync($"SELECT part || ' ' || (original IS NOT NULL) FROM scfd.stored_member_rewrites WHERE target = '{Revisions}' ORDER BY part"))
            .Should().Equal(["2 false", "3 true"], "only the revision that held both names cannot rename back");

        var (versions, records) = (await VersionsAsync(), await RowsAsync(Records));
        await ExecuteAsync(MigrationSql("Apply"));
        (await VersionsAsync()).Should().Equal(versions, "a rerun finds no old name");
        (await RowsAsync(Records)).Should().Equal(records);

        // A document written since is not the one 106 wrote, and a revision written since names the newer members.
        int since = Array.FindIndex(Documents, document => document.Target == "subjects.facts");
        await ExecuteAsync($$"""UPDATE scfd.subjects SET facts = '{"formatType":"since"}' WHERE id = '{{Id(since)}}'""");
        await ExecuteAsync($$"""
            INSERT INTO scfd.post_revisions(post_id,revision,at,updated_fields) VALUES('{{Id(0)}}',5,now(),'{formatType,type}')
            """);
        (await Runner.RollbackAsync(targetOrdinal: Before, CancellationToken.None)).ValueOrThrow().Should().Equal(Applied.Reverse());

        old[since] = """{"formatType": "since"}""";
        (await DocumentsAsync()).Should().Equal(old);
        (await RowsAsync(PriceHash)).Should().Equal("true");
        (await RevisionFieldsAsync()).Should().Equal("2 {eventKind,kind,text}", "3 {kind,type}", "4 {title}", "5 {formatType,type}");
        await ExecuteAsync(MigrationSql("Rollback"));
        (await DocumentsAsync()).Should().Equal(old, "a second rollback finds no record");

        (await Runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(Applied);
        renamed[since] = old[since];
        (await DocumentsAsync()).Should().Equal(renamed);
        (await RevisionFieldsAsync()).Should().Equal("2 {formatType,type,text}", "3 {type,type}", "4 {title}", "5 {formatType,type}");
    }

    [Fact]
    public async Task ApplyPending_ShouldMakeAStoreOfOldNamesReadableByTheApp()
    {
        using var scope = services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var delivery = scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
        var posts = scope.ServiceProvider.GetRequiredService<IPostBroker>();
        var overview = scope.ServiceProvider.GetRequiredService<IContentSourceOverviewBroker>();
        var engine = scope.ServiceProvider.GetRequiredService<ScfdEngine>();
        var source = (await registry.Declarer(scope.ServiceProvider).DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("mstar.uz", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("mstar.uz") },
        })).ValueOrThrow();
        var pipeline = (await registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = source.Id, Scope = new PipelineScope { Url = "https://mstar.uz/sitemap.xml" },
            Schedules = [new ScheduleDeclaration { Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Manual, Stage = new() { BatchSize = 4 } }],
        })).ValueOrThrow();
        var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" })).ValueOrThrow();
        var subscription = (await delivery.SubscribeAsync(new SubscriptionDeclaration
        {
            TenantId = tenant.Id, PipelineId = pipeline.Id, Schema = PostEnvelopeConstants.Schema, BackfillModeType = BackfillModeType.None,
        })).ValueOrThrow();
        await scope.ServiceProvider.GetRequiredService<IRunBroker>().StartAsync(pipeline.Id, WorkType.PostPreviewCapture);
        var envelope = JsonSerializer.Deserialize<PostEnvelope>(NewNames(Envelope), JsonOptionsConstants.Default)!;
        var post = (await posts.SaveCaptureAsync(source.Id, null, Fair, envelope)).ValueOrThrow().Post;
        // The first claim plans the run, which writes the work item and its plan.
        (await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None)).Should().NotBeNull();
        (await Runner.RollbackAsync(targetOrdinal: Before, CancellationToken.None)).ValueOrThrow();
        await ExecuteAsync($$$"""
            UPDATE scfd.posts SET base = {{{ToOld("base", EnvelopeNames)}}}, field_prov = {{{ToOld("field_prov", EnvelopeNames)}}};
            UPDATE scfd.link_readings SET fields = {{{ToOld("fields", EnvelopeNames)}}}, tier_map = {{{ToOld("tier_map", EnvelopeNames)}}},
                contacts = {{{ToOld("contacts", EnvelopeNames)}}};
            UPDATE scfd.subscription_event SET payload = {{{ToOld("payload", [.. EnvelopeNames, "state|status"])}}};
            UPDATE scfd.posts SET base = {{{ToOldFlag("base")}}};
            UPDATE scfd.link_readings SET fields = {{{ToOldFlag("fields")}}};
            UPDATE scfd.subscription_event SET payload = {{{ToOldFlag("payload")}}};
            UPDATE scfd.runs SET frozen = {{{ToOld("frozen", "kind|type", "state|status", "mode|modeType", "ai|aiModeType", "modelProcessing|modelProcessingModeType",
                "robotsPolicy|robotsPolicyType", "role|roleType", "render|renderNeedType")}}}
                #- '{contentSource,key}' #- '{contentSource,url}' #- '{contentSource,name}' #- '{contentSource,platformInstanceType}' #- '{contentSource,readMethod}';
            UPDATE scfd.work_item SET state = 'queued', lease_owner = NULL, lease_until = NULL, attempts = 0, plan_ref = {{{ToOld("plan_ref", "render|renderNeedType")}}};
            DELETE FROM scfd.step_attempts;
            UPDATE scfd.host_state SET next_allowed_at = now() - interval '1 minute';
            INSERT INTO scfd.post_tags(post_id,content_hash,revision,subject_type,timeframe_type,confidence,status,created_at)
            SELECT post_id,content_hash,revision,'event','upcoming',1,'done',now() FROM scfd.post_revisions WHERE post_id = '{{{post.Id}}}';
            INSERT INTO scfd.post_extractions(post_id,content_hash,use_case,revision,role,answer,flags,status,created_at,updated_at)
            SELECT post_id,content_hash,'extract-event',revision,'announcement','{{{OldNames(EventAnswer)}}}','{{{OldNames(EventFlags)}}}',
                'done',now(),now()
            FROM scfd.post_revisions WHERE post_id = '{{{post.Id}}}';
            """);
        await FluentActions.Awaiting(() => posts.GetPostAsync(post.Id)).Should().ThrowAsync<JsonException>("an old name leaves a required member out");

        (await Runner.ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow().Should().Equal(Applied);
        await services.GetRequiredKeyedService<NpgsqlDataSource>(ScfdModuleConstants.ServiceKey).ReloadTypesAsync(CancellationToken.None);

        var read = (await posts.GetPostAsync(post.Id)).ValueOrThrow();
        JsonNode.DeepEquals(JsonSerializer.SerializeToNode(read), JsonSerializer.SerializeToNode(post)).Should().BeTrue("the post reads as it did when saved");

        // The same capture again changes nothing, so its duplicates, revisions and readings compare as before.
        (await posts.SaveCaptureAsync(source.Id, null, Fair, envelope)).ValueOrThrow().Post.Revision.Should().Be(post.Revision);
        (await RowsAsync("SELECT revision::text FROM scfd.post_revisions")).Should().Equal(post.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture));

        var delivered = (await delivery.PullUntilAsync(subscription.Id, page => page.Data.Count > 0, null, 10)).Data[0].Data!.Value;
        delivered.GetProperty("status").GetString().Should().Be("live");
        delivered.GetProperty("base").Deserialize<PostEnvelope>(JsonOptionsConstants.Default)!.Dates[0].RoleType.Should().Be(DateRoleType.Start);
        delivered.GetProperty("base").GetProperty("extras").GetProperty("listingAi").GetProperty("flags")[0].GetProperty("field").GetString()
            .Should().Be("propertyType");

        var processed = (await overview.GetContentSourceProcessedPostAsync(source.Id, post.Id)).ValueOrThrow();
        processed.Post.Extraction!.Flags.Select(flag => flag.Field).Should().Equal(
            JsonSerializer.Deserialize<ProcessedFlagModel[]>(NewNames(EventFlags), JsonOptionsConstants.Default)!.Select(flag => flag.Field));
        processed.Post.Extraction.Event!.FormatType.Should().Be("expo");
        processed.Post.Extraction.Event.Occurrences[0].CertaintyType.Should().Be("stated");
        processed.Evidence.Select(evidence => evidence.Field).Should().Contain(["formatType", "accessType"]);

        // The claim reads the run's frozen settings and the item's plan, and writes.
        var claim = await engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None);
        claim!.Frozen.Type.Should().Be(WorkType.PostPreviewCapture);
        claim.Frozen.ContentSource.Should().BeEquivalentTo(source, options => options.Excluding(member => member.StateSinceUtc).Excluding(member => member.CreatedAtUtc));
        claim.Plan.Requirements.RenderNeedType.Should().Be(claim.Frozen.Adapter.Steps.Single(step => step.Key == claim.Plan.StepKey).Requires.RenderNeedType);
    }

    [Fact]
    public void Answers_ShouldReadAsTheirTypes()
    {
        foreach (var (answer, type) in new[] { (EventAnswer, typeof(ExtractEventAnswer)), (ListingAnswer, typeof(ExtractListingAnswer)) })
        {
            JsonSerializer.Deserialize(NewNames(answer), type, EvidenceWire.ReadOptions).Should().NotBeNull();
            FluentActions.Invoking(() => JsonSerializer.Deserialize(OldNames(answer), type, EvidenceWire.ReadOptions)).Should().Throw<JsonException>();
        }
        ListingProjection.Read(JsonSerializer.Deserialize<JsonElement>(NewNames(Listing))).Should().NotBeNull("the fixture is a listing the app reads");
    }

    /// <summary>A post envelope with every renamed member, beside keys that only look like one.</summary>
    private const string Envelope = $$$"""
        {"schema":"wod.post.v1","kind|type":"event","eventKind|formatType":"expo","title":"Fair","text":"He wrote \"kind\": and \"role\": twice.",
        "postedAt":{"value":"2026-10-01","precision|precisionLevel":"day"},
        "media":[{"kind|type":"image","url":"https://a.example/1.jpg","role":"cover"}],
        "links":[{"kind|type":"site","url":"https://a.example/"}],
        "location":{"mentions":[{"kind|type":"city","text":"Tashkent"}]},
        "prices":[{"role|roleType":"ticket","amount":10,"currency":"USD"}],
        "dates":[{"role|roleType":"start","value":"2026-12-12","precision|precisionLevel":"day","certainty|certaintyType":"stated"}],
        "contacts":[{"kind|type":"phone","value":"+998 90 000 00 00"}],
        "tags":[{"tag":"expo","version":"1","tier|tierLevel":"rules"}],
        "fieldSources":{"kind|type":{"tier|tierLevel":"rules","rule":"test"},"eventKind|formatType":{"tier|tierLevel":"rules"}},
        "extraction":{"normVersion":"test@1","rulesVersion":"test@1"},
        "extras":{"schemaOrg":{"kind":"x","role":"y","precision":"z"},
            "listingAi":{"flags":[{"field":"propertyKind|propertyType","reason":"a","proposed":null}]},
            "event":{"kind":"expo","starts":{"value":"2026-12-12","precision|precisionLevel":"day","certainty|certaintyType":"stated"},
                "deadlines":[{"kind":"application","precision|precisionLevel":"day"}],"offers":[{"role|roleType":"ticket"}],
                "links":[{"kind|type":"site"}],"media":[{"kind|type":"image","role":"cover"}],"contacts":[{"kind|type":"phone"}],
                "place":{"mentions":[{"kind|type":"city"}]},"schemaOrg":{"kind":"x","precision":"y"}},
            "listing":{{{Listing}}},
            "source":{"schema":"birbir.ad.v1","parserVersion":"1","fields":{"locale|localeType":"ru","currency|currencyType":"usd",
                "transaction|transactionType":"rent","condition|conditionType":"new","availability|availabilityType":"active",
                "attributes":{"locale":"x","currency":"y"} } } } }
        """;

    private const string Listing = """
        {"schema":"wod.listing.v1","property":{"kind|type":"apartment","marketSegment|marketSegmentType":"resale",
            "construction|constructionType":"brick","finishing|finishingType":"finished","renovation|renovationType":"euro",
            "buildYear":{"from":2020,"role|roleType":"built"}},
        "unit":{"rooms":2,"bathroomArrangement|bathroomArrangementType":"separate","furnishing|furnishingType":"furnished",
            "layout|layoutType":"studio","roomConnectivity|roomConnectivityType":"separate"},
        "offers":[{"transaction|transactionType":"rent","period|periodType":"month","price":{"amount":10,"currency":"USD"}}],
        "features":[{"code":"lift","scope|scopeType":"building","isPresent":true}],
        "publisher":{"accountClass|accountClassType":"business"},"mapping":{"sourceSchema":"birbir.ad.v1","parser":"1","version":"1"},
        "evidence":[{"path":"/property/kind|type","sourcePath":"/fields/propertyType","raw":"\"kind\": flat","method":"native"},
            {"path":"/property/buildYear/role|roleType","sourcePath":"/fields/attributes","raw":"2020","method":"native"},
            {"path":"/offers/0/transaction|transactionType","sourcePath":"/fields/transaction|transactionType","raw":"rent","method":"native"},
            {"path":"/offers/12/period|periodType","sourcePath":"/fields/attributes","raw":"month","method":"native"},
            {"path":"/offers/0/price/currency","sourcePath":"/fields/currency|currencyType","raw":"$","method":"native"},
            {"path":"/features/0/scope|scopeType","sourcePath":"/fields/attributes","raw":"lift","method":"native"},
            {"path":"/publisher/accountClass|accountClassType","sourcePath":"/fields/sellerName","raw":"a","method":"native"}],
        "unknownValues":[{"path":"/unit/layout|layoutType","sourcePath":"/fields/attributes","raw":"?","reason":"unknown"}]}
        """;

    private const string ListingAnswer = """
        {"title":"Flat","categoryPath":["flat"],"propertyKind|propertyType":"commercial","invalid|invalidReasonType":null,"offerType":"rent",
        "price":{"amount":10,"currency|currencyType":"usd","period|periodType":"month","negotiable":false,"evidence":"10","basis|basisType":"per-square-meter"},
        "item":{"propertyType":null,"buildingType":null,"yearBuilt":null,"rooms":2,"layout|layoutType":"studio",
            "areaM2":{"total":40,"living":null,"kitchen":null},"floor":1,"floors":9,"ceilingM":null,"bathrooms":{"count":1,"type":null},
            "renovation|renovationLevel":"euro","building":null},
        "furnished|furnishedType":"yes","apartmentAmenities":[],"nearbyAmenities":[],
        "location":{"district":null,"city":"Tashkent","address":null},"landmarks":[{"type":"street","name":"A","evidence":"A"}],
        "author":{"kind|type":"owner"},"noAgents":false,"relation":{"role|roleType":"announcement","changes":[],"status":null},
        "rentalTerms":{
            "deposit":{"status":"present","claims":[{"evidence":"a","value":{"amount":1,"currency|currencyType":"usd","rentMultiple":null}}]},
            "advanceRent":{"status":"present","claims":[{"evidence":"a","value":{"amount":1,"currency|currencyType":"uzs","rentMultiple":null,
                "duration":{"count":2,"unit|unitType":"month"}}}]},
            "utilities":{"status":"present","claims":[{"evidence":"a","value":{"billing|billingType":"included"}}]},
            "minimumStay":{"status":"present","claims":[{"evidence":"a","value":{"count":1,"unit|unitType":"year"}}]},
            "commission":{"status":"present","claims":[{"evidence":"a","value":{"amount":1,"currency|currencyType":"usd","percent":null,"rentMultiple":null}}]}},
        "acceptedTenants":[],"excludedTenants":[],"urgent":false,"flags":[{"field":"furnished|furnishedType","reason":"unsure","proposed":null}],
        "space":{"use|useType":"commercial","level":null,"commercialKind|commercialType":"office"}}
        """;

    private const string EventAnswer = """
        {"name":{"en":"Fair","original":null},"editionLabel":null,
        "occurrences":[{"starts":"2026-12-12","ends":null,"precision|precisionLevel":"day","certainty|certaintyType":"stated","evidence":"12.12"}],
        "place":{"venue":"Hall","city":"Tashkent","country":null},"organizer":null,"format|formatType":"expo","access|accessType":"free",
        "prices":[{"amount":1,"currency":"USD","label":null,"evidence":"1"}],
        "registration":{"opens":{"value":"2026-11-01","precision|precisionLevel":"day","evidence":"a"},
            "deadline":{"value":"2026-12-01","precision|precisionLevel":"day","evidence":"a"},"link":null},
        "participation":["visitor"],"status":"scheduled","relation":{"role|roleType":"announcement","changes":[],"status":null},
        "fashion":{"segments":[],"garmentCategories":[],"exhibitorProfile":[],"audience|audienceType":"trade"},
        "flags":[{"field":"format|formatType","reason":"unsure","proposed":null}],
        "fieldEvidence":{"name":"Fair","place":"Hall","format|formatType":"expo","access|accessType":"free","status":"on"}}
        """;

    /// <summary>Every path an event's flags take a new name for, then two that keep theirs.</summary>
    private const string EventFlags = """
        [{"field":"format|formatType","reason":"a"},{"field":"access|accessType","reason":"a"},
        {"field":"fashion.audience|audienceType","reason":"a"},{"field":"relation.role|roleType","reason":"a"},
        {"field":"occurrences[0].precision|precisionLevel","reason":"a"},{"field":"occurrences[12].certainty|certaintyType","reason":"a"},
        {"field":"registration.opens.precision|precisionLevel","reason":"a"},
        {"field":"registration.deadline.precision|precisionLevel","reason":"a","proposed":"format"},
        {"field":"occurrences","reason":"a"},{"field":"fashion.segments[1]","reason":"a"}]
        """;

    /// <summary>Every path a listing's flags take a new name for, then two that keep theirs.</summary>
    private const string ListingFlags = """
        [{"field":"propertyKind|propertyType","reason":"a"},{"field":"invalid|invalidReasonType","reason":"a"},
        {"field":"furnished|furnishedType","reason":"a"},{"field":"space.use|useType","reason":"a"},
        {"field":"space.commercialKind|commercialType","reason":"a"},{"field":"price.currency|currencyType","reason":"a"},
        {"field":"price.period|periodType","reason":"a"},{"field":"price.basis|basisType","reason":"a"},
        {"field":"item.layout|layoutType","reason":"a"},{"field":"item.renovation|renovationLevel","reason":"a"},
        {"field":"relation.role|roleType","reason":"a"},{"field":"item.bathrooms.type","reason":"a"},
        {"field":"rentalTerms.deposit.claims[0].value.curr","reason":"a"}]
        """;

    private const string Post = $$"""
        {"id":"00000000-0000-7000-8000-000000000001","state|status":"live","revision":1,"base":{{Envelope}},
        "fieldSources":{"kind|type":"00000000-0000-7000-8000-000000000002","eventKind|formatType":"00000000-0000-7000-8000-000000000002"},
        "links":[{"state|status":"live","role|roleType":"primary","lastCheckOutcome|lastCheckOutcomeType":"ok","lastCheckRunKind|lastCheckRunType":"check",
            "duplicate":{"match|matchType":"exact","similarity":1},
            "sourceFields":{"schema":"immo.ad.v1","fields":{"kind|type":"flat","locale|localeType":"ru","currency|currencyType":"usd","attributes":{"kind":"x"} } } },
            {"state|status":"gone","url":"https://a.example/2"}]}
        """;

    private const string Frozen = """
        {"kind|type":"postPreviewCapture","adapterKey":"web","stage":{"walk|walkType":"new"},
        "adapter":{"plans":{"postPreviewCapture":["list"]},"steps":[{"key":"list","role|roleType":"enumerate","requires":{"render|renderNeedType":"never"}}]},
        "pipeline":{"state|status":"paused","pauseReason|pauseReasonType":"operator","ai|aiModeType":"off","autoOff":{"reason|reasonType":"gone"},
            "scope":{"parameters":{"kind":"flat","mode":"new","state":"x"}},"steps":{"render":{"isEnabled":true}},
            "schedules":[{"kind|type":"postPreviewCapture","mode|modeType":"manual","stage":{"walk|walkType":"new"}}]},
        "contentSource":{"id":"00000000-0000-7000-8000-000000000003","state|status":"live","modelProcessing|modelProcessingModeType":"auto",
            "robotsPolicy|robotsPolicyType":"obey","capabilityPolicy":{"steps":{"render":{},"role":{} } } } }
        """;

    private static readonly Document[] Documents =
    [
        new("posts.base", Envelope),
        new("posts.field_prov", """{"title":"a","kind|type":"b","eventKind|formatType":"c"}"""),
        new("link_readings.fields", Envelope),
        new("link_readings.tier_map", """{"title":{"tier|tierLevel":"rules"},"kind|type":{"tier|tierLevel":"rules"},"eventKind|formatType":{"tier|tierLevel":"rules"}}"""),
        new("link_readings.contacts", """[{"kind|type":"phone","value":"1"},{"kind|type":"email","value":"\"kind\": x"}]"""),
        new("post_extractions.answer", ListingAnswer) { Part = "extract-listing" },
        new("post_extractions.answer", EventAnswer) { Part = "extract-event" },
        new("processing_results.result", $$"""{"schema":"saved-reading@1","title":"Flat","listing":{{Listing}},"hasDescription":true}"""),
        new("processing_results.result", """
            {"schema":"rental-terms@2","fields":[{"key":"minimumStay","claims":[{"evidence":"a","value":{"count":1,"unit|unitType":"month"}}]},
            {"key":"utilities","claims":[{"evidence":"a","value":{"billing|billingType":"included"}}]}],"inferences":[{"model":"unit"}]}
            """),
        // Another processor's result keeps its bytes, whatever its keys are called.
        new("processing_results.result", """{"schema":"independent@1","listing":{"kind":"flat","type":"sale"},"fields":[{"unit":"m2","billing":"none"}]}"""),
        new("subjects.facts", """
            {"name":{"en":"Fair"},"format|formatType":"expo","access|accessType":"free","registration":{"deadline":{"value":"2026-12-01","precision|precisionLevel":"day"}},
            "fashion":{"audience|audienceType":"trade"},"prices":[{"currency":"USD"}]}
            """) { Part = "event" },
        new("subjects.facts", """
            {"title":"Flat","propertyKind|propertyType":"apartment","item":{"rooms":2},"price":{"currency":"USD","period":"month","basis":"per-square-meter"},
            "space":{"use":"commercial","commercialKind|commercialType":"office"}}
            """) { Part = "listing" },
        new("subject_events.payload", """
            {"name":"Fair","cadence|cadenceType":"annual","occurrence":{"label":"2026","precision|precisionLevel":"day","certainty|certaintyType":"stated"},
            "previous":{"label":"2026","precision|precisionLevel":"month","certainty|certaintyType":"estimated"}}
            """),
        new("subject_occurrences.history", """
            [{"field":"dates","from":{"starts":"2026-12-12","precision":"day","certainty":"stated"},"to":null},{"field":"facts.format|formatType","from":"expo","to":"runway"},
            {"field":"facts.access|accessType","from":"free","to":null},{"field":"facts.fashion","from":{"audience|audienceType":"trade"},"to":null},
            {"field":"facts.registration","from":{"opens":{"precision|precisionLevel":"day"}},"to":null}]
            """),
        new("runs.frozen", Frozen),
        new("work_item.plan_ref", """{"stepKey":"list","lane":"web","requirements":{"render|renderNeedType":"never","minDelay":null}}"""),
        new("schedules.stage_options", """{"batchSize":4,"walk|walkType":"new"}"""),
        new("search_snapshots.criteria", """{"mode|modeType":"ai","kind":"event","realEstate":{"type":"apartment","transaction|transactionType":"rent","propertyUse|propertyUseType":"residential"}}"""),
        new("search_snapshots.method", """{"mode|modeType":"ai","sortBy|sortType":"relevance","candidateModes":["text"]}"""),
        new("subscription_event.matched", """{"verdict|verdictType":"match","clauses":[],"context":{"verdict":"mine"}}"""),
        new("subscription_event.payload", Post),

        // A flag names a member by its path, by the use case.
        new("post_extractions.flags", ListingFlags) { Part = "extract-listing" },
        new("post_extractions.flags", EventFlags) { Part = "extract-event" },

        // The listing check flags the author as author, so the model's author.kind takes that path and renames back.
        new("post_extractions.flags", """[{"field":"author.kind"}]""", """[{"field":"author"}]""", false) { Part = "extract-listing" },

        // Both paths of one member: renaming back would write the older one twice, so the record keeps the list.
        new("post_extractions.flags", """[{"field":"author.kind"},{"field":"author"}]""", """[{"field":"author"},{"field":"author"}]""")
            { Part = "extract-listing" },
        new("post_extractions.flags", """[{"field":"propertyKind"},{"field":"propertyType"}]""",
            """[{"field":"propertyType"},{"field":"propertyType"}]""") { Part = "extract-listing" },

        // A path of the other use case, one that names no member and an item with no path stay.
        new("post_extractions.flags", """
            [{"field":"format"},{"field":"occurrences[0].precision"},{"field":"item.furnished"},{"field":null},{"reason":"a"},null,3]
            """) { Part = "extract-listing" },
        new("post_extractions.flags", """[{"field":"propertyKind"},{"field":"price.currency"},{"field":"author.kind"}]""")
            { Part = "extract-event" },
        new("post_extractions.flags", "[]") { Part = "extract-listing" },

        // Every other source's native fields.
        Source("etagi.ad.v1", """{"locale|localeType":"ru","transaction|transactionType":"sale","priceCurrency|priceCurrencyType":"usd"}"""),
        Source("immo.ad.v1", """{"kind|type":"flat","locale|localeType":"ru","currency|currencyType":"usd"}"""),
        Source("realt24.ad.v1", """{"locale|localeType":"ru","transaction|transactionType":"sale","currency|currencyType":"usd"}"""),
        Source("realting.ad.v1", """{"deal|dealType":"sale"}"""),
        Source("joymee.ad.v1", """{"availability":"x","currency":"y","deal":"z"}"""),
        new("link_readings.fields", $$"""{"extras":{"listingAi":{"answer":{{ListingAnswer}},"kind":"x"} } }"""),

        // Both names: the new one stays, and only the whole old document can bring the other back.
        new("posts.field_prov", """{"kind":"a","type":"b"}""", """{"type":"b"}"""),
        new("posts.base", """{"dates":[{"role":"start","roleType":"end"}],"extras":{}}""", """{"dates":[{"roleType":"end"}],"extras":{}}"""),
        new("subjects.facts", """{"format":"expo","formatType":"runway"}""", """{"formatType":"runway"}""") { Part = "event" },

        // What a source gained since comes from its row, and the auto-off reason in the wire's casing.
        new("runs.frozen", $$"""{"contentSource":{"id":"{{SourceId}}","family":"site"},"pipeline":{"autoOff":{"reason":"fetch_timeout"} } }""",
            $$"""
            {"contentSource":{"id":"{{SourceId}}","family":"site","key":"mstar_website","name":"MStar","url":"https://mstar.example/",
            "platformInstanceType":"other","readMethod":"sitemap"},"pipeline":{"autoOff":{"reasonType":"fetchTimeout"} } }
            """),

        // Odd documents pass as they are.
        .. new[] { "null", "3", "\"kind\"", "[]", "{}", """{"kinds":1}""", """{"extras":null,"dates":null,"prices":3}""",
            """{"extras":{"listing":"x","event":[],"source":3,"listingAi":null}}""", """{"extras":[]}""" }.Select(odd => new Document("posts.base", odd)),
        .. new[] { "null", "[]", """{"contentSource":null,"pipeline":[],"adapter":{"steps":null}}""" }.Select(odd => new Document("runs.frozen", odd)),
        .. new[] { """{"links":null}""", """{"links":[null,3],"base":null,"fieldSources":[]}""" }.Select(odd => new Document("subscription_event.payload", odd)),
        .. new[] { "[]", """[null,{"field":null},3]""" }.Select(odd => new Document("subject_occurrences.history", odd)),
        new("work_item.plan_ref", "null"),
        new("processing_results.result", """{"listing":null,"fields":"x"}"""),
    ];

    private const string SourceId = "00000000-0000-7000-8000-0000000106aa";

    /// <summary>Every name the envelope fixture gives twice.</summary>
    private static readonly string[] EnvelopeNames = [.. Pair().Matches(Envelope).Select(pair => pair.Value).Distinct()];

    private static readonly Capture Fair = new()
    {
        ExternalKey = "fair", Url = "https://mstar.uz/fair", RequestUrl = "https://mstar.uz/fair", FinalUrl = "https://mstar.uz/fair",
        CapturedAtUtc = DateTimeOffset.UtcNow, Body = Encoding.UTF8.GetBytes("Fair"), ContentProjection = "Fair", HttpStatus = 200, ContentType = "text/html",
    };

    private const string PriceHash = """
        SELECT (r.prices_hash = sha256(convert_to((p.base -> 'prices')::text, 'UTF8')))::text
        FROM scfd.post_revisions r JOIN scfd.posts p ON p.id = r.post_id WHERE r.prices_hash IS NOT NULL
        """;

    private const string Records = "SELECT to_jsonb(r)::text || r.xmin FROM scfd.stored_member_rewrites r ORDER BY target, row_id, part";

    private const string Revisions = "post_revisions.updated_fields";

    /// <summary>Each table's row id, and the columns and values a row needs beside its document.</summary>
    private static readonly Dictionary<string, (string Id, string Columns, string Values)> Tables = new()
    {
        ["posts"] = ("id", "kind,state_since,first_seen_at,last_updated_at", "'event',now(),now(),now()"),
        ["link_readings"] = ("link_id", "capture_id,captured_at,extractor_version,updated_at", "gen_random_uuid(),now(),'rules@5',now()"),
        ["post_extractions"] = ("post_id", "use_case,content_hash,revision,role,status,created_at,updated_at",
            "'{part}',decode(repeat('ab',32),'hex'),1,'announcement','done',now(),now()"),
        ["processing_results"] = ("capture_id", "processor,link_id,run_id,next_ready_at", "'saved-reading@1',gen_random_uuid(),gen_random_uuid(),now()"),
        ["subjects"] = ("id", "subject_type,name,name_key,first_seen_at,last_seen_at,created_at,updated_at", "'{part}','Fair','fair',now(),now(),now(),now()"),
        ["subject_events"] = ("event_id", "subject_id,subject_type,type,occurred_at", "gen_random_uuid(),'event','subject.created',now()"),
        ["subject_occurrences"] = ("id", "subject_id,label,starts,precision_level,certainty_type,created_at,updated_at",
            "gen_random_uuid(),'2026','2026-12-12','day','stated',now(),now()"),
        ["runs"] = ("id", "pipeline_id,type,trigger_type,scheduled_for,queued_at,status", "gen_random_uuid(),'capture','manual',now(),now(),'completed'"),
        ["work_item"] = ("id", "run_id,pipeline_id,host_key,step,target,due_at,not_before,created_at",
            "gen_random_uuid(),gen_random_uuid(),'a.example','list','a',now(),now(),now()"),
        ["schedules"] = ("id", "pipeline_id,type,mode_type,created_at", "gen_random_uuid(),'capture','manual',now()"),
        ["search_snapshots"] = ("id", "expires_at,is_candidate_limit_reached,page_size,{other}", "now(),false,10,'{}'"),
        ["subscription_event"] = ("event_id", "subscription_id,item_id,type,occurred_at", "gen_random_uuid(),gen_random_uuid()::text,'post.new',now()"),
    };

    [GeneratedRegex(@"(\w+)\|(\w+)")]
    private static partial Regex Pair();

    private static string OldNames(string fixture) => Pair().Replace(fixture, "$1");

    private static string NewNames(string fixture) => Pair().Replace(fixture, "$2");

    private static Document Source(string schema, string fields) => new("link_readings.fields",
        $$$"""{"extras":{"source":{"schema":"{{{schema}}}","parserVersion":"1","fields":{{{fields}}} } } }""");

    private static string Id(int row) => $"00000000-0000-7000-8000-0000010600{row:x2}";

    /// <summary>Builds the SQL that gives a column's document the old name of each pair.</summary>
    private static string ToOld(string column, params string[] pairs) => pairs.Select(pair => pair.Split('|'))
        .Aggregate($"{column}::text", (sql, pair) => $"replace({sql},'\"{pair[1]}\": ','\"{pair[0]}\": ')") + "::jsonb";

    private static string MigrationSql(string file)
    {
        using var stream = typeof(ScfdModuleConstants).Assembly.GetManifestResourceStream($"Migrations/{Migration}/{file}.sql")!;
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }

    /// <summary>Builds the SQL that gives a document the old path of the flag in <see cref="Envelope"/>.</summary>
    private static string ToOldFlag(string column) =>
        $"replace({column}::text,'\"field\": \"propertyType\"','\"field\": \"propertyKind\"')::jsonb";

    /// <summary>Inserts each document in a row of its table, without the rows it would refer to.</summary>
    private async Task SeedDocumentsAsync()
    {
        var sql = new StringBuilder("SET session_replication_role = replica;");
        foreach (var (row, document) in Documents.Index())
        {
            var (id, columns, values) = Tables[document.Table];
            string other = document.Column == "criteria" ? "method" : "criteria";
            // A done extraction holds an answer beside its flags.
            var (beside, besideValue) = document.Column == "flags" ? (",answer", ",'{}'") : ("", "");
            sql.AppendLine($"INSERT INTO scfd.{document.Table}({id},{columns.Replace("{other}", other)}{beside},{document.Column}) "
                + $"VALUES('{Id(row)}',{values.Replace("{part}", document.Part)}{besideValue},'{document.Old}');");
        }
        sql.AppendLine($$"""
            INSERT INTO scfd.post_revisions(post_id,revision,at,updated_fields,prices_hash)
            SELECT id,1,now(),'{created}',sha256(convert_to((base -> 'prices')::text,'UTF8')) FROM scfd.posts WHERE id = '{{Id(0)}}';
            INSERT INTO scfd.post_revisions(post_id,revision,at,updated_fields)
            SELECT '{{Id(0)}}', seeded.revision, now(), seeded.fields
            FROM (VALUES (2,'{eventKind,kind,text}'::text[]),(3,'{kind,type}'),(4,'{title}')) AS seeded (revision, fields);
            INSERT INTO scfd.content_sources(id,key,name,content_publisher_id,content_publisher_key,platform_instance_type,url,read_method,created_at,updated_at)
            VALUES('{{SourceId}}','mstar_website','MStar',gen_random_uuid(),'mstar','other','https://mstar.example/','sitemap',now(),now());
            """);
        await ExecuteAsync(sql.ToString());
    }

    private Task<List<string>> DocumentsAsync() => ReadAsync(column => $"{column}::text");

    private Task<List<string>> VersionsAsync() => ReadAsync(_ => "xmin::text");

    private Task<List<string>> RevisionFieldsAsync() =>
        RowsAsync("SELECT revision || ' ' || updated_fields::text FROM scfd.post_revisions WHERE revision > 1 ORDER BY revision");

    private Task<List<string>> ReadAsync(Func<string, string> expression) => RowsAsync(string.Join(" UNION ALL ", Documents.Select((document, row) =>
        $"SELECT value FROM (SELECT {row} AS row, {expression(document.Column)} AS value FROM scfd.{document.Table} WHERE {Tables[document.Table].Id} = '{Id(row)}') AS stored{row}")));

    /// <summary>Spells documents as jsonb stores them.</summary>
    private Task<List<string>> StoredFormAsync(IEnumerable<string> documents) =>
        RowsAsync(string.Join(" UNION ALL ", documents.Select(document => $"SELECT '{document}'::jsonb::text")));

    private async Task<List<string>> RowsAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync())
            rows.Add(reader.GetString(0));

        return rows;
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Represents a stored document before and after 106.</summary>
    /// <param name="Target">The table and column.</param>
    /// <param name="Old">The document as stored before.</param>
    /// <param name="New">The document 106 writes.</param>
    /// <param name="IsKeptWhole">Whether renaming back would not give the old document.</param>
    private sealed record Document(string Target, string Old, string New, bool IsKeptWhole)
    {
        internal Document(string target, string names) : this(target, OldNames(names), NewNames(names), false) { }

        internal Document(string target, string old, string renamed) : this(target, old, renamed, true) { }

        /// <summary>Gets the use case or subject type that tells which names the document holds.</summary>
        internal string Part { get; init; } = "";

        internal string Table => Target.Split('.')[0];

        internal string Column => Target.Split('.')[1];
    }
}
