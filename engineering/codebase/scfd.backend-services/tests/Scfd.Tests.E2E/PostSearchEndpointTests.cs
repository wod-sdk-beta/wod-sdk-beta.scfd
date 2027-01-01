using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Eca.ContentPackages.Models;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Client;
using WoD.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Budget;
using WoD.Sdk.Beta.Be.Scfd.Module.Search;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Client.Reads;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Search;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Eca.ContentPublishers.Models;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Testing;
using WoD.Sdk.Beta.Be.Scfd.Module.Registration;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using static Scfd.Tests.Shared.ApiResponses;
using RealEstateProgram = Scfd.RealEstate.Api.Program;

namespace Scfd.Tests.E2E;

/// <summary>Checks the real search endpoints against the migrated post store.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class PostSearchEndpointTests(ScfdApiFixture fixture)
{
    [Fact]
    public async Task RealEstateSearch_ShouldUseSeparateRoutesAndKeepPagesInTheirListingCategory()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("estate_search");
        // The deployed packages would store sources of their own; the directory below must hold only the test's.
        await using var collector = ScfdApiFixture.CreateHost(database,
            services: services => services.RemoveAll<ContentPackageDeclaration>().RemoveAll<PipelinePlanDeclaration>().RemoveAll<SourceReaderBinding>());
        using var collectorClient = collector.CreateClient();
        collectorClient.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        using var scope = collector.Services.CreateScope();
        var services = scope.ServiceProvider;
        var work = await RegisterAsync(services);

        var apartment = await SaveAsync(services, work, "Central apartment balcony", "Apartment near the park.",
            listing: Listing(ListingPropertyType.Apartment, ListingTransactionType.Rent));
        var commercialApartment = await SaveAsync(services, work with { Url = work.Url + "-shop" },
            "Street-level apartment for a shop", "This apartment is for sale for commercial use.",
            listing: Listing(ListingPropertyType.Apartment, ListingTransactionType.Sale));
        var house = await SaveAsync(services, work with { Url = work.Url + "-house" },
            "Detached house and garden", "House for monthly rent.",
            listing: Listing(ListingPropertyType.House, ListingTransactionType.Rent));
        await SaveAsync(services, work with { Url = work.Url + "-event" },
            "Apartment architecture opening", "An event about apartment design.");
        await using (var db = new NpgsqlConnection(database))
        {
            await db.OpenAsync();
            await using var record = new NpgsqlCommand($$$"""
                INSERT INTO scfd.post_extractions (post_id, content_hash, use_case, revision, role,
                    status, answer, created_at, updated_at)
                SELECT p.id, {{{PostTagsContent.SqlHash("p.base")}}}, 'extract-listing', p.revision,
                    'announcement', 'done', '{"propertyType":"apartment","offerType":"sale","space":{"useType":"commercial"}}', now(), now()
                FROM scfd.posts p WHERE p.id = @post
                """, db);
            record.Parameters.AddWithValue("post", commercialApartment.Post.Id);
            (await record.ExecuteNonQueryAsync()).Should().Be(1);
        }

        var registry = services.GetRequiredService<IRegistrationBroker>();
        var tenantKey = (await registry.IssueApiKeyAsync(work.TenantId,
            new ApiKeyIssue { Name = "Listing reader", Scopes = ["posts:read"] })).ValueOrThrow().Secret;
        var ranker = new ScriptedAiModelCaller { Respond = ScoreBatch };
        await using var realEstate = new WebApiTestHost<RealEstateProgram>
        {
            ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseSettings:ConnectionString"] = database,
                ["Scfd:Operator:ApiKey"] = ScfdApiFixture.OperatorKey,
                ["AllowedHosts"] = "localhost",
                ["Logging:LogLevel:Default"] = "Warning",
            }),
            ConfigureHostHook = builder => builder.ConfigureHostConfiguration(configuration =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Scfd:Processing:Ai:Enabled"] = "true",
                    ["Scfd:Search:AnswersEnabled"] = "true",
                })),
            ConfigureServicesHook = registrations =>
            {
                registrations.AddFakeFiles();
                registrations.AddSingleton<IAiModelCaller>(ranker);
            },
        };
        using var reader = realEstate.CreateClient();
        reader.DefaultRequestHeaders.Add("X-Api-Key", tenantKey);
        using var operatorClient = realEstate.CreateClient();
        operatorClient.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);

        string apartments = "/api/apartments/search?";
        string houses = "/api/houses/search?";
        string commercial = "/api/commercial/search?";
        (await collectorClient.GetAsync($"/api/search?searchText=apartment"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await collectorClient.GetAsync(apartments)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await reader.GetAsync($"/api/search?searchText=apartment"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        Hits(await DataAsync(await reader.GetAsync(houses))).Should().Equal(house.Post.Id);
        Hits(await DataAsync(await reader.GetAsync(commercial))).Should().Equal(commercialApartment.Post.Id);
        (await reader.GetAsync(apartments + "&modeType=vector&searchText=apartment")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var filtered = await DataAsync(await reader.GetAsync(apartments + "&transactionType=rent&propertyUseType=residential"));
        Hits(filtered).Should().Equal(apartment.Post.Id);
        filtered.GetProperty("hits")[0].GetProperty("listing").GetProperty("nativeFacts")
            .GetProperty("unit").GetProperty("rooms").GetInt32().Should().Be(2);
        Hits(await DataAsync(await reader.GetAsync(apartments + "&transactionType=sale&propertyUseType=commercial")))
            .Should().Equal(commercialApartment.Post.Id);

        var first = await DataAsync(await reader.GetAsync(apartments + "&pageSize=1"));
        var searchId = first.GetProperty("searchId").GetGuid();
        (await DataAsync(await reader.GetAsync(apartments + "&pageSize=1"))).GetProperty("searchId").GetGuid()
            .Should().Be(searchId);
        var next = $"&searchId={searchId}&pageToken=1";
        // A page of another listing type and a filter beside a saved page are refused against the saved search.
        (await RefusedAsync(reader, houses + next)).Should().Be(("searchId", "search.saved_search_unavailable"));
        (await RefusedAsync(reader, apartments + next + "&transactionType=rent")).Should().Be(("searchId", "search.saved_page_takes_no_filters"));
        (await RefusedAsync(reader, apartments + "&dateFilter.type=eventDate&dateFilter.start=2026-10-17"))
            .Should().Be(("dateFilter.type", "search.listing_event_date"));
        var second = await DataAsync(await reader.GetAsync(apartments + next));
        Hits(first).Concat(Hits(second)).Should().BeEquivalentTo([apartment.Post.Id, commercialApartment.Post.Id]);

        (await operatorClient.PostAsync("/api/listings/index", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var ai = await DataAsync(await reader.GetAsync(apartments + "&modeType=ai&searchText=apartment"));
        Hits(ai).Should().BeEquivalentTo([apartment.Post.Id, commercialApartment.Post.Id]);
        ai.GetProperty("method").GetProperty("candidateModes").EnumerateArray().Select(mode => mode.GetString())
            .Should().Equal("text");
        ranker.Requests.Should().ContainSingle();

        var clientServices = new ServiceCollection();
        clientServices.AddScfdClient(options => { options.BaseAddress = collectorClient.BaseAddress; options.ApiKey = tenantKey; })
            .ConfigurePrimaryHttpMessageHandler(() => collector.Server.CreateHandler());
        clientServices.AddScfdRealEstateClient(options => { options.BaseAddress = reader.BaseAddress; options.ApiKey = tenantKey; })
            .ConfigurePrimaryHttpMessageHandler(() => realEstate.Server.CreateHandler());
        using var clients = clientServices.BuildServiceProvider();
        var directory = (await clients.GetRequiredService<IContentSourceDirectoryBroker>().GetAvailableContentSourcesAsync()).ValueOrThrow();
        var broker = clients.GetRequiredService<IRealEstateSearchBroker>();
        var savedPage = (await broker.SearchListingsAsync(new(RealEstateListingType.Apartment), new PostSearchQuery
        {
            SearchId = searchId, PageToken = 1, PageSize = 1,
        })).ValueOrThrow();

        directory.ContentSources.Should().ContainSingle().Which.Id.Should().Be(work.ContentSourceId);
        savedPage.Hits.Should().ContainSingle().Which.PostId.Should().Be(Hits(second).Single());
    }

    [Fact]
    public async Task RealEstateSearch_ShouldFindImportedBirBirRentalsFromTheirSavedContentSourceFacts()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("birbir_search");
        await using var collector = ScfdApiFixture.CreateHost(database, services: services => services.AddEveryRegisteredSource());
        using var importer = collector.CreateClient();
        importer.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);

        var setup = await DataAsync(await importer.PostAsJsonAsync("/api/marketplace/haven/setup", new { }));
        var tenantId = setup.GetProperty("tenantId").GetGuid();
        const string url = "https://birbir.uz/ru/tashkent/cat/nedvizhimost/arenda/kvartiry/o/test-1842";
        var saved = await DataAsync(await importer.PostAsJsonAsync("/api/marketplace/haven/searches/birbir-apartments-rent/listings",
            new
            {
                externalId = "1842", url, title = "Fixture apartment in Mirobod", priceText = "450 USD",
                city = "Tashkent", district = "Mirobod",
                attributes = new Dictionary<string, string> { ["Комнаты"] = "2", ["Площадь"] = "61 м²" },
            }));
        var postId = saved.GetProperty("post").GetProperty("id").GetGuid();

        using var scope = collector.Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var key = (await registry.IssueApiKeyAsync(tenantId,
            new ApiKeyIssue { Name = "BirBir listing reader", Scopes = ["posts:read"] })).ValueOrThrow().Secret;
        await using var realEstate = new WebApiTestHost<RealEstateProgram>
        {
            ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseSettings:ConnectionString"] = database,
                ["AllowedHosts"] = "localhost",
                ["Logging:LogLevel:Default"] = "Warning",
            }),
            ConfigureServicesHook = fakeFiles => fakeFiles.AddFakeFiles(),
        };
        using var reader = realEstate.CreateClient();
        reader.DefaultRequestHeaders.Add("X-Api-Key", key);

        string apartments = "/api/apartments/search?";
        var rentals = await DataAsync(await reader.GetAsync(apartments + "&transactionType=rent&propertyUseType=residential"));

        Hits(rentals).Should().Equal(postId);
        var hit = rentals.GetProperty("hits")[0];
        hit.GetProperty("externalUrl").GetString().Should().Be(url);
        var facts = hit.GetProperty("listing").GetProperty("nativeFacts");
        facts.GetProperty("unit").GetProperty("rooms").GetInt32().Should().Be(2);
        facts.GetProperty("unit").GetProperty("totalAreaM2").GetDecimal().Should().Be(61);
        facts.GetProperty("offers")[0].GetProperty("price").GetProperty("amount").GetDecimal().Should().Be(450);
        facts.GetProperty("place").GetProperty("district").GetString().Should().Be("Mirobod");
        Hits(await DataAsync(await reader.GetAsync(apartments + "&transactionType=sale"))).Should().BeEmpty();
    }

    [Fact]
    public async Task ListingBrowse_ShouldKeepItsPagesAndTotals_InAPoolMixingListingsOtherKindsAndOtherTransactions()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("listing_browse");
        await using var collector = ScfdApiFixture.CreateHost(database);
        using var scope = collector.Services.CreateScope();
        var services = scope.ServiceProvider;
        var work = await RegisterAsync(services);
        var start = new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
        int hour = 0;

        // Each post is an hour newer than the one before, so a browse lists them newest first.
        async Task<Guid> SaveNextAsync(string name, ListingProjection? listing = null)
        {
            return (await SaveAsync(services, work with { Url = $"{work.Url}-{name}" }, $"Fixture {name}",
                $"The {name} post.",
                published: start.AddHours(++hour), listing: listing)).Post.Id;
        }

        var rent = await SaveNextAsync("rent", Listing(ListingPropertyType.Apartment, ListingTransactionType.Rent));
        var commercialSale = await SaveNextAsync("commercial-sale", Listing(ListingPropertyType.Apartment, ListingTransactionType.Sale));
        var rentOrSale = await SaveNextAsync("rent-or-sale", Listing(ListingPropertyType.Apartment, ListingTransactionType.Sale) with
        {
            Offers = [new(TransactionType: ListingTransactionType.Sale), new(TransactionType: ListingTransactionType.Rent)],
        });
        var house = await SaveNextAsync("house", Listing(ListingPropertyType.House, ListingTransactionType.Rent));
        var answered = await SaveNextAsync("answered");
        var tagged = await SaveNextAsync("tagged");
        var staleTag = await SaveNextAsync("stale-tag");
        var untagged = await SaveNextAsync("untagged");
        var invalid = await SaveNextAsync("invalid", Listing(ListingPropertyType.Apartment, ListingTransactionType.Rent));
        var staleAnswer = await SaveNextAsync("stale-answer");
        var office = await SaveNextAsync("office");
        var birBir = await SaveNextAsync("birbir");
        var duplicate = await SaveNextAsync("duplicate", Listing(ListingPropertyType.Apartment, ListingTransactionType.Sale));

        // Native and BirBir facts outrank an answer; stale answers do not apply; the duplicate shares a publisher.
        var answers = new Dictionary<Guid, string>
        {
            [rent] = """{"propertyType":"house","offerType":"sale"}""",
            [commercialSale] = """{"propertyType":"apartment","offerType":"sale","space":{"useType":"commercial"}}""",
            [answered] = """{"propertyType":"apartment","offerType":"rent-or-sale"}""",
            [tagged] = """{"propertyType":"apartment","offerType":"rent"}""",
            [staleTag] = """{"propertyType":"apartment","offerType":"rent"}""",
            [untagged] = """{"propertyType":"apartment","offerType":"rent"}""",
            [invalid] = """{"propertyType":"apartment","offerType":"rent","invalidReasonType":"not-a-listing"}""",
            [staleAnswer] = """{"propertyType":"apartment","offerType":"rent"}""",
            [office] = """{"propertyType":"commercial","offerType":"rent","space":{"commercialType":"office"}}""",
            [birBir] = """{"propertyType":"room","offerType":"sale"}""",
        };
        await using (var db = new NpgsqlConnection(database))
        {
            await db.OpenAsync();
            string hash = PostTagsContent.SqlHash("p.base");
            await using var setup = new NpgsqlCommand($$"""
                UPDATE scfd.posts SET kind = 'listing' WHERE id = ANY(@listingKind);
                UPDATE scfd.posts SET base = base || jsonb_build_object('extras', coalesce(base->'extras', '{}') || jsonb_build_object(
                    'source', jsonb_build_object('schema', 'birbir.ad.v1',
                        'fields', jsonb_build_object('propertyType', 'apartment', 'transactionType', 'rent'))))
                WHERE id = @birBir;
                UPDATE scfd.posts SET base = jsonb_set(base, '{tags}',
                    base->'tags' || jsonb_build_array(jsonb_set(base->'tags'->0, '{tag}', '"deal:fast"')))
                WHERE id = ANY(@fast);
                INSERT INTO scfd.post_extractions (post_id, content_hash, use_case, revision, role, status, answer,
                    created_at, updated_at)
                SELECT p.id, CASE WHEN p.id = @staleAnswer THEN sha256('older content'::bytea) ELSE {{hash}} END,
                    'extract-listing', p.revision, 'announcement', 'done', a.answer::jsonb, now(), now()
                FROM scfd.posts p JOIN unnest(@answered, @answers) AS a(post, answer) ON a.post = p.id;
                INSERT INTO scfd.post_tags (post_id, content_hash, revision, subject_type, timeframe_type, status, created_at)
                SELECT p.id, CASE WHEN p.id = @staleTag THEN sha256('older content'::bytea) ELSE {{hash}} END,
                    p.revision, 'listing', 'evergreen', 'done', now()
                FROM scfd.posts p WHERE p.id = ANY(@tagged);
                INSERT INTO scfd.post_duplicates ( link_id, reference_link_id, match, similarity, matched_at)
                SELECT  l.id, reference.id, 'exact', 1, now()
                FROM scfd.post_links l JOIN scfd.post_links reference ON reference.post_id = @rent
                WHERE l.post_id = @duplicate;
                """, db);
            setup.Parameters.AddWithValue("listingKind", new[] { answered, staleAnswer, office, birBir });
            setup.Parameters.AddWithValue("birBir", birBir);
            setup.Parameters.AddWithValue("fast", new[] { rentOrSale, birBir, staleTag });
            setup.Parameters.AddWithValue("staleAnswer", staleAnswer);
            setup.Parameters.AddWithValue("answered", answers.Keys.ToArray());
            setup.Parameters.AddWithValue("answers", answers.Values.ToArray());
            setup.Parameters.AddWithValue("staleTag", staleTag);
            setup.Parameters.AddWithValue("tagged", new[] { tagged, staleTag });
            setup.Parameters.AddWithValue("rent", rent);
            setup.Parameters.AddWithValue("duplicate", duplicate);
            (await setup.ExecuteNonQueryAsync()).Should().Be(4 + 1 + 3 + answers.Count + 2 + 1);
        }

        var registry = services.GetRequiredService<IRegistrationBroker>();
        var key = (await registry.IssueApiKeyAsync(work.TenantId,
            new ApiKeyIssue { Name = "Listing browser", Scopes = ["posts:read"] })).ValueOrThrow().Secret;
        await using var realEstate = new WebApiTestHost<RealEstateProgram>
        {
            ConfigureConfigurationHook = configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DatabaseSettings:ConnectionString"] = database,
                ["AllowedHosts"] = "localhost",
                ["Logging:LogLevel:Default"] = "Warning",
            }),
            ConfigureServicesHook = fakeFiles => fakeFiles.AddFakeFiles(),
        };
        using var reader = realEstate.CreateClient();
        reader.DefaultRequestHeaders.Add("X-Api-Key", key);

        async Task<object?> TotalAsync(JsonElement data)
        {
            await using var db = new NpgsqlConnection(database);
            await db.OpenAsync();
            await using var total = new NpgsqlCommand("SELECT count(*)::integer FROM scfd.search_matches WHERE search_id = @search", db);
            total.Parameters.AddWithValue("search", data.GetProperty("searchId").GetGuid());

            return await total.ExecuteScalarAsync();
        }

        // One page holds every match, so the page shows the whole saved ranking and its total.
        async Task<JsonElement> BrowseAsync(string route, params Guid[] expected)
        {
            var data = await DataAsync(await reader.GetAsync($"/api/{route}&pageSize=50"));
            Hits(data).Should().Equal(expected, route);
            (await TotalAsync(data)).Should().Be(expected.Length, route);

            return data;
        }

        string queryStart = "?";
        await BrowseAsync($"apartments/search{queryStart}", duplicate, birBir, tagged, answered, rentOrSale, commercialSale);
        await BrowseAsync($"apartments/search{queryStart}&transactionType=rent", birBir, tagged, answered, rentOrSale, rent);
        await BrowseAsync($"apartments/search{queryStart}&transactionType=sale", duplicate, answered, rentOrSale, commercialSale);
        await BrowseAsync($"apartments/search{queryStart}&propertyUseType=residential", duplicate, birBir, tagged, answered, rentOrSale);
        await BrowseAsync($"apartments/search{queryStart}&propertyUseType=commercial", commercialSale);
        await BrowseAsync($"apartments/search{queryStart}&tag=deal:fast", birBir, rentOrSale);
        await BrowseAsync($"houses/search{queryStart}", house);
        await BrowseAsync($"offices/search{queryStart}", office);
        await BrowseAsync($"rooms/search{queryStart}");
        var commercial = await BrowseAsync($"commercial/search{queryStart}", office, commercialSale);

        var facts = commercial.GetProperty("hits").EnumerateArray().Select(hit => hit.GetProperty("listing")).Select(listing =>
            $"{listing.GetProperty("type").GetString()}|{listing.GetProperty("propertyUseType").GetString()}|"
            + string.Join(',', listing.GetProperty("transactions").EnumerateArray().Select(item => item.GetString())));
        facts.Should().Equal("office|commercial|rent", "apartment|commercial|sale");

        var first = await DataAsync(await reader.GetAsync($"/api/apartments/search{queryStart}&transactionType=rent&pageSize=2"));
        string saved = $"apartments/search{queryStart}&searchId={first.GetProperty("searchId").GetGuid()}&pageToken=";
        var second = await DataAsync(await reader.GetAsync($"/api/{saved}1"));
        var last = await DataAsync(await reader.GetAsync($"/api/{saved}2"));

        (await TotalAsync(first)).Should().Be(5);
        Hits(first).Should().Equal(birBir, tagged);
        first.GetProperty("hasMore").GetBoolean().Should().BeTrue();
        Hits(second).Should().Equal(answered, rentOrSale);
        second.GetProperty("hasMore").GetBoolean().Should().BeTrue();
        Hits(last).Should().Equal(rent);
        last.GetProperty("hasMore").GetBoolean().Should().BeFalse();
    }

    private static ListingProjection Listing(ListingPropertyType kind, ListingTransactionType transaction)
    {
        return new()
        {
            Property = new(kind),
            Unit = new(Rooms: 2),
            Offers = [new(TransactionType: transaction)],
            Mapping = new("test-listing", null, "test@1"),
        };
    }

    [Fact]
    public async Task Search_ShouldRankCurrentPostsWithOriginalLinks()
    {
        using var scope = fixture.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var work = await RegisterAsync(services);
        var other = await RegisterAsync(services);
        var saved = await SaveAsync(services, work, "Текстильная выставка", "Ремесленники представят ткани в Ташкенте.");
        var otherPost = await SaveAsync(services, other, "Выставка", "Другая выставка в Ташкенте.");
        var registry = services.GetRequiredService<IRegistrationBroker>();
        string key = (await registry.IssueApiKeyAsync(work.TenantId,
            new ApiKeyIssue { Name = "Search reader", Scopes = ["posts:read"] })).ValueOrThrow().Secret;
        using var reader = fixture.CreateClient(key);
        using var anonymous = fixture.CreateClient();

        (await anonymous.GetAsync($"/api/content-sources/available")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var choices = await DataAsync(await reader.GetAsync($"/api/content-sources/available"));

        choices.GetProperty("contentSources").EnumerateArray().Select(choice => choice.GetProperty("id").GetGuid()).Should().Contain(work.ContentSourceId);

        var details = await DataAsync(await reader.GetAsync(PostRouteConstants.ById(saved.Post.Id)));

        details.GetProperty("id").GetGuid().Should().Be(saved.Post.Id);
        (await reader.GetAsync(PostRouteConstants.ById(otherPost.Post.Id))).StatusCode.Should().Be(HttpStatusCode.OK, "one shared pool");

        // The pool holds the other source's post too: the ranked page is this source's own.
        var request = Request(work, "выставка") with { ContentSourceFilter = new() { IncludeContentSourceIds = [work.ContentSourceId] } };
        (await SearchAsync(anonymous, request)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SearchAsync(reader, request with { PageSize = 0 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(reader, request with { PageSize = 501 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(reader, request with { PageToken = -1 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(reader, request with { PageToken = 1 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var data = await DataAsync(await SearchAsync(reader, request with { Type = PostSearchType.Event, Tag = "topic:textile" },
            omitPageSize: true, omitPageToken: true));
        var hits = data.GetProperty("hits");
        hits.GetArrayLength().Should().Be(1);
        var hit = hits[0];
        hit.GetProperty("postId").GetGuid().Should().Be(saved.Post.Id);
        hit.GetProperty("externalUrl").GetString().Should().Be(work.Url);
        hit.GetProperty("rank").GetInt32().Should().Be(1);
        hit.GetProperty("closeness").GetDouble().Should().BeInRange(0.5, 1.0);
        data.GetProperty("pageSize").GetInt32().Should().Be(5);
        data.GetProperty("pageToken").GetInt32().Should().Be(0);
        data.GetProperty("method").GetProperty("modeType").GetString().Should().Be("text");

        var savedPage = new PostSearchQuery
        {
            
            SearchId = data.GetProperty("searchId").GetGuid(),
            PageSize = data.GetProperty("pageSize").GetInt32(),
        };

        (await SearchAsync(reader, savedPage with { ModeType = PostSearchModeType.Text })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var replay = await DataAsync(await SearchAsync(reader, savedPage, omitPageSize: true, omitPageToken: true));

        replay.GetProperty("pageSize").GetInt32().Should().Be(5);
        replay.GetProperty("pageToken").GetInt32().Should().Be(0);

        var emptyPagination = await DataAsync(await reader.GetAsync(
            $"/api/_test/post-search?searchId={savedPage.SearchId}&pageToken=&pageSize="));

        emptyPagination.GetProperty("pageSize").GetInt32().Should().Be(5);
        emptyPagination.GetProperty("pageToken").GetInt32().Should().Be(0);
        (await DataAsync(await SearchAsync(reader, savedPage with { PageSize = 1 }))).GetProperty("pageSize").GetInt32().Should().Be(1);
        (await reader.GetAsync($"/api/_test/post-search?query=exhibition"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await reader.GetAsync($"/api/_test/post-search?searchText=exhibition&pageToken=null"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await reader.GetAsync($"/api/_test/post-search?searchText=exhibition&type=unrecognized"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        await SaveAsync(services, work, "Керамическая мастерская", "Мастера покажут гончарный круг.");

        (await DataAsync(await SearchAsync(reader, request))).GetProperty("hits").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Search_ShouldIntersectContentSourceAndPublisherFiltersAndPreferExactTitles()
    {
        using var scope = fixture.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var publisher = (await ModuleSourceDeclarer.From(services).DeclareContentPublisherAsync(new ContentPublisherSpec
            { Logo = ContentPublisherTestLogo.Svg, Key = new OrganizationKey("arts_publisher"), Name = "Arts publisher", Description = "Arts events." })).ValueOrThrow();
        var publisherKey = new OrganizationKey(publisher.Key);
        var first = await RegisterAsync(services, publisherKey);
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var second = await DeclareContentSourceAsync(registry, first.TenantId, authority: 50, publisherKey);
        var third = await DeclareContentSourceAsync(registry, first.TenantId, authority: 50);
        await SaveAsync(services, first, "Art Bazaar", "Meet the woodcarvers from Kokand.");
        await SaveAsync(services, second, "Art Bazaar program", "Prints made by learners in the city museum.");
        await SaveAsync(services, third, "Textile art in Samarkand", "Visit the bazaar to see silk demonstrations.");

        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var request = Request(first, "art bazaar");
        var unfiltered = (await DataAsync(await SearchAsync(admin, request))).GetProperty("hits");

        unfiltered.GetArrayLength().Should().Be(3);
        unfiltered[0].GetProperty("contentSourceId").GetGuid().Should().Be(first.ContentSourceId);
        unfiltered[0].GetProperty("closeness").GetDouble().Should().Be(1);
        unfiltered[1].GetProperty("contentSourceId").GetGuid().Should().Be(second.ContentSourceId);

        var intersection = request with
        {
            ContentSourceFilter = new() { IncludeContentPublisherIds = [publisher.Id], IncludeContentSourceIds = [first.ContentSourceId, third.ContentSourceId] },
        };
        var matching = await DataAsync(await SearchAsync(admin, intersection));
        matching.GetProperty("hits").GetArrayLength().Should().Be(1);

        var reordered = intersection with
        {
            ContentSourceFilter = intersection.ContentSourceFilter with { IncludeContentSourceIds = [third.ContentSourceId, first.ContentSourceId, third.ContentSourceId] },
        };
        (await DataAsync(await SearchAsync(admin, reordered))).GetProperty("searchId").GetGuid()
            .Should().Be(matching.GetProperty("searchId").GetGuid());

        var exclusion = request with { ContentSourceFilter = new() { IncludeContentPublisherIds = [publisher.Id], ExcludeContentSourceIds = [second.ContentSourceId] } };
        var filtered = (await DataAsync(await SearchAsync(admin, exclusion))).GetProperty("hits");

        filtered.GetArrayLength().Should().Be(1);
        filtered[0].GetProperty("contentSourceId").GetGuid().Should().Be(first.ContentSourceId);

        var excludedPublisher = request with { ContentSourceFilter = new() { ExcludeContentPublisherIds = [publisher.Id] } };
        (await DataAsync(await SearchAsync(admin, excludedPublisher))).GetProperty("hits")[0].GetProperty("contentSourceId").GetGuid()
            .Should().Be(third.ContentSourceId);
        (await SearchAsync(admin, intersection with { ContentSourceFilter = intersection.ContentSourceFilter with { ExcludeContentSourceIds = [first.ContentSourceId] } }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(admin, intersection with { ContentSourceFilter = intersection.ContentSourceFilter with { ExcludeContentPublisherIds = [publisher.Id] } }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Search_ShouldFilterAndSortByOneDateRangeIncludingOverlappingEvents()
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("search_dates");
        await using var host = ScfdApiFixture.CreateHost(database);
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var source = await RegisterAsync(services);
        var start = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
        var saturday = new DateOnly(2026, 10, 17);
        var single = await SaveAsync(services, source, "Studio bazaar", "Silversmiths present new work in the gallery.",
            published: start.AddDays(1), dates: [new() { RoleType = DateRoleType.Start, Value = "2026-10-17", PrecisionLevel = DatePrecisionLevel.Day }]);
        var ongoing = await SaveAsync(services, source with { Url = source.Url + "/ongoing" }, "Studio bazaar week", "Meet seven visiting artists.",
            published: start, dates:
            [
                new() { RoleType = DateRoleType.Start, Value = "2026-10-13", PrecisionLevel = DatePrecisionLevel.Day },
                new() { RoleType = DateRoleType.End, Value = "2026-10-19", PrecisionLevel = DatePrecisionLevel.Day },
            ]);
        var monthwide = await SaveAsync(services, source with { Url = source.Url + "/november" }, "November studio bazaar", "Tickets are available from the curator.",
            published: start.AddDays(2), dates: [new() { RoleType = DateRoleType.Start, Value = "2026-11", PrecisionLevel = DatePrecisionLevel.Month }]);
        var fallback = await SaveAsync(services, source with { Url = source.Url + "/extracted" }, "Studio bazaar ceramic edition", "Shows on 23 September and 18–20 October.",
            dates: [new() { RoleType = DateRoleType.Start, Value = "--09-23", PrecisionLevel = DatePrecisionLevel.Day }]);
        var today = DateOnly.FromDateTime(fallback.Post.FirstSeenAtUtc.UtcDateTime);
        await using var db = new NpgsqlConnection(database);
        await db.OpenAsync();
        // The two first posts were collected on earlier days; a clock moved by days would replay every timer of the host.
        await using (var collected = new NpgsqlCommand("""
            UPDATE scfd.posts SET first_seen_at = first_seen_at - CASE id WHEN @single THEN interval '2 days' ELSE interval '1 day' END
            WHERE id IN (@single, @ongoing)
            """, db))
        {
            collected.Parameters.AddWithValue("single", single.Post.Id);
            collected.Parameters.AddWithValue("ongoing", ongoing.Post.Id);
            (await collected.ExecuteNonQueryAsync()).Should().Be(2);
        }
        var request = Request(source, "studio bazaar");

        var post = await DataAsync(await SearchAsync(admin, request with
        {
            DateFilter = new(PostSearchDateType.PostDate, DateOnly.FromDateTime(start.DateTime), DateOnly.FromDateTime(start.AddDays(1).DateTime)),
        }));

        post.GetProperty("method").GetProperty("sortType").GetString().Should().Be("postDate");
        Hits(post).Should().Equal(single.Post.Id, ongoing.Post.Id);

        var postFollowUpCapture = await DataAsync(await SearchAsync(admin, request with
        {
            DateFilter = new(PostSearchDateType.CollectedDate, today.AddDays(-2), today.AddDays(-1)),
        }));

        postFollowUpCapture.GetProperty("method").GetProperty("sortType").GetString().Should().Be("collectedDate");
        Hits(postFollowUpCapture).Should().Equal(ongoing.Post.Id, single.Post.Id);

        var eventPage = await SearchAsync(admin, request with { DateFilter = new(PostSearchDateType.EventDate, saturday, saturday), PageSize = 1 });

        (eventPage.Headers.CacheControl?.NoStore).Should().BeTrue();

        var events = await DataAsync(eventPage);

        events.GetProperty("method").GetProperty("sortType").GetString().Should().Be("eventDate");
        Hits(events).Should().Equal(ongoing.Post.Id);
        var next = new PostSearchQuery
        {
            
            SearchId = events.GetProperty("searchId").GetGuid(),
            PageToken = events.GetProperty("nextPageToken").GetInt32(),
            PageSize = events.GetProperty("pageSize").GetInt32(),
        };

        await using (var legacy = new NpgsqlCommand("""
            UPDATE scfd.search_snapshots
            SET criteria = criteria || '{"pageSize":null,"query":null,"pageToken":0,"includeAnswer":false}'::jsonb
            WHERE id = @id
            """, db))
        {
            legacy.Parameters.AddWithValue("id", next.SearchId!.Value);
            (await legacy.ExecuteNonQueryAsync()).Should().Be(1);
        }

        Hits(await DataAsync(await SearchAsync(admin, next, omitPageSize: true))).Should().Equal(single.Post.Id);
        (await SearchAsync(admin, next with { DateFilter = new(PostSearchDateType.EventDate, End: saturday) }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var monthEnd = new DateOnly(2026, 11, 30);
        Hits(await DataAsync(await SearchAsync(admin, request with
            { DateFilter = new(PostSearchDateType.EventDate, monthEnd, monthEnd) }))).Should().Equal(monthwide.Post.Id);

        await using var extraction = new NpgsqlCommand("""
            INSERT INTO scfd.post_extractions(post_id, content_hash, use_case, revision, role, status,
                answer, created_at, updated_at)
            SELECT p.id, sha256(convert_to(coalesce(p.base->>'title', '') || chr(31) || coalesce(p.base->>'text', ''), 'UTF8')),
                'extract-event', p.revision, 'announcement', 'done',
                '{"occurrences":[{"starts":"2026-09-23","certaintyType":"stated"},
                {"starts":"2026-10-18","ends":"2026-10-20","certaintyType":"stated"}]}'::jsonb, now(), now()
            FROM scfd.posts p WHERE p.id = @id
            """, db);
        extraction.Parameters.AddWithValue("id", fallback.Post.Id);
        (await extraction.ExecuteNonQueryAsync()).Should().Be(1);
        var later = request with { DateFilter = new(PostSearchDateType.EventDate, saturday.AddDays(2), saturday.AddDays(2)) };
        Hits(await DataAsync(await SearchAsync(admin, later))).Should().Equal(ongoing.Post.Id, fallback.Post.Id);

        var route = $"/api/_test/post-search?searchText=studio%20bazaar";
        (await admin.GetAsync(route + "&dateFilter.type=postDate&dateFilter.type=eventDate&dateFilter.start=2026-10-17"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await admin.GetAsync(route + "&dateFilter.type=collectedDate&dateFilter.start=2026-02-30"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(admin, request with { DateFilter = new(null, Start: saturday) })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(admin, request with { DateFilter = new(PostSearchDateType.EventDate, saturday, saturday.AddDays(-1)) }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(admin, request with { DateFilter = new(PostSearchDateType.CollectedDate) })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private static IEnumerable<Guid> Hits(JsonElement data)
    {
        return data.GetProperty("hits").EnumerateArray().Select(hit => hit.GetProperty("postId").GetGuid());
    }

    private static async Task<(string Property, string Code)> RefusedAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").EnumerateArray().Single();
        return (error.GetProperty("property").GetString()!, error.GetProperty("code").GetString()!);
    }

    [Fact]
    public async Task Search_ShouldLeaveOutAPost_WhenItsContentSourceIsTurnedOff()
    {
        using var scope = fixture.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var work = await RegisterAsync(services);
        await SaveAsync(services, work, "Watercolor workshop", "Learn to paint landscapes.");
        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var request = Request(work, "watercolor") with { ContentSourceFilter = new() { IncludeContentSourceIds = [work.ContentSourceId] } };
        Hits(await DataAsync(await SearchAsync(admin, request))).Should().ContainSingle();

        (await ContentSourceRunControls.SetAsync(fixture.Host.Services, work.ContentSourceId, isTurnedOn: false)).ValueOrThrow();

        Hits(await DataAsync(await SearchAsync(admin, request with { SearchText = "landscapes" }))).Should().BeEmpty();
    }

    [Fact]
    public async Task Answer_ShouldReturnVerifiedCitationTargetsAndSkipTheModelWithoutEligibleEvidence()
    {
        var caller = new ScriptedAiModelCaller();
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("search_answer");
        await using var host = ScfdApiFixture.CreateHost(database,
            new Dictionary<string, string?>
            {
                ["Scfd:Processing:Ai:Enabled"] = "true",
                ["Scfd:Search:AnswersEnabled"] = "true",
            }, services => services.AddSingleton<IAiModelCaller>(caller));
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var work = await RegisterAsync(services);
        await SaveAsync(services, work, "Ceramics workshop", "The ceramics workshop takes place on 14 December.");
        await PostSearchPrompt.EnsureAsync(services.GetRequiredService<IPromptsBroker>(), PostTagsConstants.DefaultModel, CancellationToken.None);
        var request = Request(work, "When is the ceramics workshop?") with { ModeType = PostSearchModeType.Ai, ShouldIncludeAnswer = true };

        var ranked = ScriptedAiModelCaller.Answer("""{"scores":[{"id":1,"score":95}]}""");
        caller.Enqueue(ranked, ScriptedAiModelCaller.Answer("""{"claims":[{"text":"The workshop is on 14 December.","citations":[1]}]}"""));
        var answer = (await DataAsync(await SearchAsync(admin, request))).GetProperty("answer");

        answer.GetProperty("claims")[0].GetProperty("citations")[0].GetInt32().Should().Be(1);
        answer.GetProperty("evidence")[0].GetProperty("externalUrl").GetString().Should().Be(work.Url);

        caller.Enqueue(ScriptedAiModelCaller.Answer("""{"claims":[{"text":"A claim.","citations":[999]}]}"""));
        (await SearchAsync(admin, request)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        caller.Requests.Should().HaveCount(3);
        caller.Requests[^1].User.Should().StartWith("Question:");

        (await ContentSourceRunControls.SetAsync(host.Services, work.ContentSourceId, isTurnedOn: false)).ValueOrThrow();
        var insufficient = (await DataAsync(await SearchAsync(admin, request))).GetProperty("answer");

        insufficient.GetProperty("claims").GetArrayLength().Should().Be(0);
        insufficient.GetProperty("evidence").GetArrayLength().Should().Be(0);
        caller.Requests.Should().HaveCount(3);
    }

    [Fact]
    public async Task AiSearch_ShouldReuseEquivalentRequestsUntilThePromptOrReuseWindowChanges()
    {
        var caller = new ScriptedAiModelCaller { Respond = ScoreBatch };
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("search_reuse");
        await using var host = ScfdApiFixture.CreateHost(database,
            new Dictionary<string, string?>
            {
                ["Scfd:Processing:Ai:Enabled"] = "true",
                ["Scfd:Search:AnswersEnabled"] = "true",
            }, services => services.AddSingleton<IAiModelCaller>(caller));
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var source = await RegisterAsync(services);
        await SaveAsync(services, source, "Ceramics workshop", "Learn to work with clay.");
        await PostSearchPrompt.EnsureAsync(services.GetRequiredService<IPromptsBroker>(), PostTagsConstants.DefaultModel, CancellationToken.None);
        var request = Request(source, "ceramics workshop") with { ModeType = PostSearchModeType.Ai };

        var first = await DataAsync(await SearchAsync(admin, request));
        var firstId = first.GetProperty("searchId").GetGuid();
        firstId.Version.Should().Be(7);
        var equivalent = await DataAsync(await SearchAsync(admin, request with { SearchText = "  ceramics workshop  " }, omitPageSize: true));

        equivalent.GetProperty("searchId").GetGuid().Should().Be(firstId);
        caller.Requests.Should().ContainSingle();

        var newSize = await DataAsync(await SearchAsync(admin, request with { PageSize = 1 }));

        newSize.GetProperty("searchId").GetGuid().Should().NotBe(firstId);
        caller.Requests.Should().HaveCount(2);

        const string rankUseCase = "harvest-search-rank";
        var prompts = services.GetRequiredService<IPromptsBroker>();
        var original = (await prompts.ListPromptsAsync(rankUseCase)).ValueOrThrow().Single();
        var updated = (await prompts.SavePromptAsync(new PromptDraft
        {
            UseCase = rankUseCase,
            SystemTemplate = original.SystemTemplate + "\nUse the updated rubric.",
            UserTemplate = original.UserTemplate,
            Parameters = original.Parameters,
        })).ValueOrThrow();
        var revised = await DataAsync(await SearchAsync(admin, request));
        var revisedId = revised.GetProperty("searchId").GetGuid();

        revisedId.Should().NotBe(firstId);
        revised.GetProperty("method").GetProperty("models")[0].GetProperty("promptVersion").GetInt32().Should().Be(updated.Version);
        caller.Requests.Should().HaveCount(3);

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var afterWindow = await DataAsync(await SearchAsync(admin, request));

        afterWindow.GetProperty("searchId").GetGuid().Should().NotBe(revisedId);
        caller.Requests.Should().HaveCount(4);

        var continuation = new PostSearchQuery { SearchId = firstId, PageSize = request.PageSize };
        (await DataAsync(await SearchAsync(admin, continuation))).GetProperty("searchId").GetGuid().Should().Be(firstId);
        caller.Requests.Should().HaveCount(4);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AiSearch_ShouldRankInBatchesAndReuseSavedOrderAfterRestart(bool sortByDate)
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("search_pages");
        var caller = new ScriptedAiModelCaller { Respond = ScoreBatch };
        Guid searchId;
        HashSet<Guid> firstPage;
        JsonElement method;
        await using (var host = ScfdApiFixture.CreateHost(database, new Dictionary<string, string?>
        {
            ["Scfd:Processing:Ai:Enabled"] = "true",
            ["Scfd:Search:AnswersEnabled"] = "true",
        }, services => services.AddSingleton<IAiModelCaller>(caller)))
        {
            using var admin = host.CreateClient();
            admin.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
            using var scope = host.Services.CreateScope();
            var source = await RegisterAsync(scope.ServiceProvider);
            await SeedSearchMatchesAsync(database, source, 517);
            await PostSearchPrompt.EnsureAsync(scope.ServiceProvider.GetRequiredService<IPromptsBroker>(),
                PostTagsConstants.DefaultModel, CancellationToken.None);

            var request = Request(source, "catalog result") with
            {
                ModeType = PostSearchModeType.Ai, PageSize = 500,
                DateFilter = sortByDate ? new(PostSearchDateType.PostDate, End: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1))) : null,
            };
            var found = await DataAsync(await SearchAsync(admin, request));
            var hits = found.GetProperty("hits");
            hits.GetArrayLength().Should().Be(500);
            hits[0].GetProperty("title").GetString().Should().Be(sortByDate ? "Catalog result 0517" : "Catalog result 0001");
            hits[0].GetProperty("closeness").GetDouble().Should().Be(sortByDate ? 0.7 : 1);
            hits[499].GetProperty("rank").GetInt32().Should().Be(500);
            found.GetProperty("pageToken").GetInt32().Should().Be(0);
            found.GetProperty("nextPageToken").GetInt32().Should().Be(1);
            found.GetProperty("hasMore").GetBoolean().Should().BeTrue();
            method = found.GetProperty("method");
            method.GetProperty("ranking").GetString().Should().Be("aiRelevance");
            method.GetProperty("sortType").GetString().Should().Be(sortByDate ? "postDate" : "relevance");
            method.GetProperty("rankingBatches").GetInt32().Should().Be(17);
            method.GetProperty("models")[0].GetProperty("stage").GetString().Should().Be("rerank");
            caller.Requests.Should().HaveCount(17);
            searchId = found.GetProperty("searchId").GetGuid();
            firstPage = hits.EnumerateArray().Select(hit => hit.GetProperty("postId").GetGuid()).ToHashSet();
        }

        // Change one revision and make another citation unreadable before booting a host without the AI module.
        await using var db = new NpgsqlConnection(database);
        await db.OpenAsync();
        await using (var update = new NpgsqlCommand("""
            UPDATE scfd.posts SET revision = revision + 1
            WHERE id IN (SELECT post_id FROM scfd.search_matches WHERE position = 501)
            """, db))
            (await update.ExecuteNonQueryAsync()).Should().Be(1);
        await using (var invalid = new NpgsqlCommand("""
            UPDATE scfd.post_links SET url = 'https://[invalid]/post'
            WHERE id IN (SELECT link_id FROM scfd.search_matches WHERE position = 502)
            """, db))
            (await invalid.ExecuteNonQueryAsync()).Should().Be(1);

        await using var resumed = ScfdApiFixture.CreateHost(database);
        using var client = resumed.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        var nextRequest = new PostSearchQuery { SearchId = searchId, PageToken = 1, PageSize = 500 };
        var next = await DataAsync(await SearchAsync(client, nextRequest));
        var remaining = next.GetProperty("hits");
        next.GetProperty("pageToken").GetInt32().Should().Be(1);
        remaining.GetArrayLength().Should().Be(15);
        remaining[0].GetProperty("rank").GetInt32().Should().Be(503);
        if (sortByDate)
        {
            remaining[14].GetProperty("title").GetString().Should().Be("Catalog result 0001");
            remaining[14].GetProperty("closeness").GetDouble().Should().Be(1);
        }
        remaining.EnumerateArray().Should().NotContain(hit => firstPage.Contains(hit.GetProperty("postId").GetGuid()));
        next.GetProperty("hasMore").GetBoolean().Should().BeFalse();
        JsonElement.DeepEquals(next.GetProperty("method"), method).Should().BeTrue();
        (await SearchAsync(client, nextRequest with { SearchText = "changed query" })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var missing = await DataAsync(await SearchAsync(client, nextRequest with { PageSize = 2, PageToken = 250 }));

        missing.GetProperty("hits").GetArrayLength().Should().Be(0);
        missing.GetProperty("nextPageToken").GetInt32().Should().Be(251);

        var later = await DataAsync(await SearchAsync(client, nextRequest with { PageSize = 2, PageToken = 251 }));

        later.GetProperty("hits").EnumerateArray().Select(hit => hit.GetProperty("rank").GetInt32()).Should().Equal(503, 504);

        var beyond = await DataAsync(await SearchAsync(client, nextRequest with { PageToken = int.MaxValue }));

        beyond.GetProperty("hits").GetArrayLength().Should().Be(0);
        beyond.GetProperty("hasMore").GetBoolean().Should().BeFalse();
        await using var expire = new NpgsqlCommand("UPDATE scfd.search_snapshots SET expires_at = TIMESTAMPTZ '2000-01-01 00:00:00Z'", db);
        await expire.ExecuteNonQueryAsync();

        (await SearchAsync(client, nextRequest)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        caller.Requests.Should().HaveCount(17);
    }

    [Theory]
    [InlineData(0, 1, false, "The model budget is exhausted.")]
    [InlineData(1, 40, false, "The model did not return valid scores for every search batch.")]
    [InlineData(1, 1, true, "The model returned no valid grounded answer.")]
    public async Task AiSearch_ShouldMakeNoFurtherModelCall_OnceTheBudgetIsHard(
        int paidCalls,
        int posts,
        bool wantsAnswer,
        string refusal)
    {
        await using var database = await ScfdTestDatabase.CreateMigratedAsync("search_budget");
        // Forty posts are two ranking batches; one post is a single batch and then the answer.
        var caller = new ScriptedAiModelCaller
        {
            Respond = call => call.User.StartsWith("Question:", StringComparison.Ordinal)
                ? ScriptedAiModelCaller.Answer("""{"claims":[{"text":"A claim.","citations":[1]}]}""")
                : ScoreBatch(call),
        };
        await using var host = ScfdApiFixture.CreateHost(database, new Dictionary<string, string?>
        {
            ["Scfd:Processing:Ai:Enabled"] = "true",
            ["Scfd:Search:AnswersEnabled"] = "true",
        }, services => services.AddSingleton<IAiModelCaller>(caller)
            .AddSingleton<IProcessingBudget>(new HardAfter(caller, paidCalls)));
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        using var scope = host.Services.CreateScope();
        var source = await RegisterAsync(scope.ServiceProvider);
        await SeedSearchMatchesAsync(database, source, posts);
        await PostSearchPrompt.EnsureAsync(scope.ServiceProvider.GetRequiredService<IPromptsBroker>(),
            PostTagsConstants.DefaultModel, CancellationToken.None);
        var request = Request(source, "catalog result") with { ModeType = PostSearchModeType.Ai, ShouldIncludeAnswer = wantsAnswer };

        using var response = await SearchAsync(admin, request);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Contain(refusal);
        caller.Requests.Should().HaveCount(paidCalls);
    }

    private static AiCallResult ScoreBatch(AiCallRequest request)
    {
        const string marker = "Candidates (JSON):\n";
        using var parsed = JsonDocument.Parse(request.User[(request.User.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..]);
        var scores = parsed.RootElement.EnumerateArray().Select(item => new
        {
            id = item.GetProperty("id").GetInt32(),
            score = item.GetProperty("title").GetString() == "Catalog result 0001" ? 100 : 70,
        });
        return ScriptedAiModelCaller.Answer(JsonSerializer.Serialize(new { scores }));
    }

    private static async Task SeedSearchMatchesAsync(
        string database,
        SearchContentSource source,
        int count)
    {
        await using var db = new NpgsqlConnection(database);
        await db.OpenAsync();
        await using var insert = new NpgsqlCommand("""
            WITH sample AS MATERIALIZED (
                SELECT i, gen_random_uuid() AS post_id, gen_random_uuid() AS link_id, @url || '/' || i AS url
                FROM generate_series(1, @count) i
            ), posts AS (
                INSERT INTO scfd.posts (id, kind, state_since, first_seen_at, last_updated_at, published_at, base, field_prov)
                SELECT post_id, 'event', now(), now(), now(), now() + i * interval '1 second',
                    jsonb_build_object('title', 'Catalog result ' || lpad(i::text, 4, '0'), 'text', 'Review this event.',
                        'extraction', jsonb_build_object('normVersion', 'test@1', 'rulesVersion', 'test@1')),
                    jsonb_build_object('title', link_id::text, 'text', link_id::text)
                FROM sample RETURNING id
            )
            INSERT INTO scfd.post_links (id, content_source_id, post_id, external_key, url, url_key,
                state_since, first_seen_at, last_updated_at)
            SELECT link_id, @source, post_id, url, url, decode(md5(url), 'hex'), now(), now(), now()
            FROM sample JOIN posts ON id = post_id
            """, db);
        insert.Parameters.AddWithValue("count", count);
        insert.Parameters.AddWithValue("source", source.ContentSourceId);
        insert.Parameters.AddWithValue("url", source.Url);
        (await insert.ExecuteNonQueryAsync()).Should().Be(count);
    }

    private static PostSearchQuery Request(SearchContentSource source, string text)
    {
        return new() { SearchText = text, PageSize = 5 };
    }

    private static Task<HttpResponseMessage> SearchAsync(
        HttpClient client,
        PostSearchQuery query,
        bool omitPageSize = false,
        bool omitPageToken = false)
    {
        var model = JsonSerializer.SerializeToElement(query, WoD.Sdk.Beta.Be.Foundation.Serialization.JsonOptionsConstants.Default);
        var parameters = QueryParameters(model).Where(parameter =>
            (!omitPageSize || parameter.Key != "pageSize") && (!omitPageToken || parameter.Key != "pageToken"));

        return client.GetAsync(QueryHelpers.AddQueryString("/api/_test/post-search", parameters));
    }

    private static IEnumerable<KeyValuePair<string, string?>> QueryParameters(JsonElement model, string prefix = "")
    {
        foreach (var field in model.EnumerateObject())
        {
            var name = prefix + field.Name;
            switch (field.Value.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var parameter in QueryParameters(field.Value, field.Name == "contentSourceFilter" ? "" : name + "."))
                        yield return parameter;
                    break;
                case JsonValueKind.Array:
                    foreach (var value in field.Value.EnumerateArray())
                        yield return KeyValuePair.Create<string, string?>(name, value.ToString());
                    break;
                case JsonValueKind.Null:
                    break;
                default:
                    yield return KeyValuePair.Create<string, string?>(name, field.Value.ToString());
                    break;
            }
        }
    }

    private static async Task<SearchContentSource> RegisterAsync(IServiceProvider services, OrganizationKey? publisherKey = null)
    {
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var slug = $"search-{Guid.NewGuid():N}";
        var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = slug, Name = "Search fixture" })).ValueOrThrow();
        return await DeclareContentSourceAsync(registry, tenant.Id, authority: 50, publisherKey);
    }

    private static async Task<SearchContentSource> DeclareContentSourceAsync(
        IRegistrationBroker registry,
        Guid tenantId,
        short authority,
        OrganizationKey? publisherKey = null)
    {
        var host = $"search-{Guid.NewGuid():N}.example";
        var source = (await registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(host, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = publisherKey ?? await registry.Declarer().PublisherKeyAsync(host) },
        })).ValueOrThrow();

        return new(tenantId, source.Id, $"https://{host}/events/post");
    }

    private static async Task<CaptureSaveResult> SaveAsync(
        IServiceProvider services,
        SearchContentSource source,
        string title,
        string text,
        string? originKey = null,
        DateTimeOffset? published = null,
        IReadOnlyList<PostDate>? dates = null,
        ListingProjection? listing = null)
    {
        var capture = new Capture
        {
            ExternalKey = source.Url, Url = source.Url, FinalUrl = source.Url, RequestUrl = source.Url,
            CapturedAtUtc = DateTimeOffset.UtcNow, HttpStatus = 200, ContentProjection = text, Body = Encoding.UTF8.GetBytes(text),
            OriginKey = originKey, PublishedAtUtc = published,
        };
        var envelope = new PostEnvelope
        {
            Type = listing is null ? PostType.Event : PostType.Listing, Title = title, Text = text, Dates = dates ?? [],
            Extras = listing is null ? new Dictionary<string, JsonElement>() :
                new Dictionary<string, JsonElement> { ["listing"] = listing.ToJson() },
            Tags = [new PostTag { Tag = "topic:textile", TierLevel = ExtractionTierLevel.Rules }],
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };

        return (await services.GetRequiredService<IPostBroker>().SaveCaptureAsync(source.ContentSourceId, null, capture, envelope))
            .ValueOrThrow();
    }

    private sealed record SearchContentSource(
        Guid TenantId,
        Guid ContentSourceId,
        string Url);

    /// <summary>Reads the budget as spent once the model has been called <paramref name="paidCalls"/> times.</summary>
    private sealed class HardAfter(ScriptedAiModelCaller caller, int paidCalls) : IProcessingBudget
    {
        /// <inheritdoc />
        public Task<BudgetReading> ReadAsync(CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new BudgetReading
            {
                Status = caller.Requests.Count >= paidCalls ? BudgetStatus.Hard : BudgetStatus.Open,
                WindowStartUtc = DateTimeOffset.UnixEpoch, SpentMicroUsd = 0, ReadAtUtc = DateTimeOffset.UnixEpoch,
            });
        }
    }
}
