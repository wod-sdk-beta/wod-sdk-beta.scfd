using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Tests.Shared;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Ai.Prompts;
using WoW.Two.Sdk.Beta.Be.Ai.Providers;
using WoW.Two.Sdk.Beta.Be.Ai.Testing.Providers;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Client;
using WoW.Two.Sdk.Beta.Be.Scfd.Domain.Search.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Search;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Reads;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Search;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Tenants;
using WoW.Two.Sdk.Beta.Be.Testing;
using RealEstateProgram = Scfd.RealEstate.Api.Program;

namespace Scfd.Tests.E2E;

/// <summary>Checks the real search endpoints against the migrated post store.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class PostSearchEndpointTests(ScfdApiFixture fixture)
{
    [Fact]
    public async Task RealEstateSearch_ShouldUseSeparateRoutesAndKeepPagesInTheirListingCategory()
    {
        string database = (await PostgresServer.SharedAsync()).NewDatabase("estate_search");
        await using var collector = ScfdApiFixture.CreateHost(database);
        using var collectorClient = collector.CreateClient();
        collectorClient.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        using var scope = collector.Services.CreateScope();
        var services = scope.ServiceProvider;
        var work = await RegisterAsync(services, embeddings: true);

        var apartment = await SaveAsync(services, work, "Central apartment balcony", "Apartment near the park.",
            listing: Listing(ListingPropertyKind.Apartment, ListingTransaction.Rent));
        var commercialApartment = await SaveAsync(services, work with { Url = work.Url + "-shop" },
            "Street-level apartment for a shop", "This apartment is for sale for commercial use.",
            listing: Listing(ListingPropertyKind.Apartment, ListingTransaction.Sale));
        var house = await SaveAsync(services, work with { Url = work.Url + "-house" },
            "Detached house and garden", "House for monthly rent.",
            listing: Listing(ListingPropertyKind.House, ListingTransaction.Rent));
        await SaveAsync(services, work with { Url = work.Url + "-event" },
            "Apartment architecture opening", "An event about apartment design.");
        await using (var db = new NpgsqlConnection(database))
        {
            await db.OpenAsync();
            await using var record = new NpgsqlCommand($$$"""
                INSERT INTO scfd.post_extractions (post_id, content_hash, use_case, revision, role,
                    status, answer, created_at, updated_at)
                SELECT p.id, {{{PostTagsContent.SqlHash("p.base")}}}, 'extract-listing', p.revision,
                    'announcement', 'done', '{"propertyKind":"apartment","offerType":"sale","space":{"use":"commercial"}}', now(), now()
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
                registrations.AddSingleton<IPostSearchEmbeddings>(new SearchEmbeddings());
                registrations.Configure<WoW.Two.Sdk.Beta.Be.Scfd.Module.ScfdModuleOptions>(options => options.EmbeddingsEnabled = true);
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
        (await reader.GetAsync(apartments + "&mode=vector")).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var filtered = await DataAsync(await reader.GetAsync(apartments + "&transaction=rent&propertyUse=residential"));
        Hits(filtered).Should().Equal(apartment.Post.Id);
        filtered.GetProperty("hits")[0].GetProperty("listing").GetProperty("nativeFacts")
            .GetProperty("unit").GetProperty("rooms").GetInt32().Should().Be(2);
        Hits(await DataAsync(await reader.GetAsync(apartments + "&transaction=sale&propertyUse=commercial")))
            .Should().Equal(commercialApartment.Post.Id);

        var first = await DataAsync(await reader.GetAsync(apartments + "&pageSize=1"));
        var searchId = first.GetProperty("searchId").GetGuid();
        (await DataAsync(await reader.GetAsync(apartments + "&pageSize=1"))).GetProperty("searchId").GetGuid()
            .Should().Be(searchId);
        var next = $"&searchId={searchId}&pageToken=1";
        (await reader.GetAsync(houses + next)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await reader.GetAsync(apartments + next + "&transaction=rent")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var second = await DataAsync(await reader.GetAsync(apartments + next));
        Hits(first).Concat(Hits(second)).Should().BeEquivalentTo([apartment.Post.Id, commercialApartment.Post.Id]);

        var index = $"/api/listings/index";
        (await reader.PostAsync(index, null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await DataAsync(await operatorClient.PostAsync(index, null))).GetProperty("indexed").GetInt32().Should().Be(3);

        var vector = await DataAsync(await reader.GetAsync(apartments + "&mode=vector&searchText=apartment"));
        Hits(vector).Should().BeEquivalentTo([apartment.Post.Id, commercialApartment.Post.Id]);
        var ai = await DataAsync(await reader.GetAsync(apartments + "&mode=ai&searchText=apartment"));
        Hits(ai).Should().BeEquivalentTo([apartment.Post.Id, commercialApartment.Post.Id]);
        ranker.Requests.Should().ContainSingle();

        var clientServices = new ServiceCollection();
        clientServices.AddScfdClient(options => { options.BaseAddress = collectorClient.BaseAddress; options.ApiKey = tenantKey; })
            .ConfigurePrimaryHttpMessageHandler(() => collector.Server.CreateHandler());
        clientServices.AddScfdRealEstateClient(options => { options.BaseAddress = reader.BaseAddress; options.ApiKey = tenantKey; })
            .ConfigurePrimaryHttpMessageHandler(() => realEstate.Server.CreateHandler());
        using var clients = clientServices.BuildServiceProvider();
        var directory = (await clients.GetRequiredService<IScfdReadBroker>().GetAllPostSources()).ValueOrThrow();
        var broker = clients.GetRequiredService<IRealEstateSearchBroker>();
        var savedPage = (await broker.SearchListings(new(RealEstateListingType.Apartment), new PostSearchQuery
        {
            SearchId = searchId, PageToken = 1, PageSize = 1,
        })).ValueOrThrow();

        directory.PostSources.Should().ContainSingle().Which.Id.Should().Be(work.PostSourceId);
        savedPage.Hits.Should().ContainSingle().Which.PostId.Should().Be(Hits(second).Single());
    }

    [Fact]
    public async Task RealEstateSearch_ShouldFindImportedBirBirRentalsFromTheirSavedPostSourceFacts()
    {
        string database = (await PostgresServer.SharedAsync()).NewDatabase("birbir_search");
        await using var collector = ScfdApiFixture.CreateHost(database);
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
        };
        using var reader = realEstate.CreateClient();
        reader.DefaultRequestHeaders.Add("X-Api-Key", key);

        string apartments = "/api/apartments/search?";
        var rentals = await DataAsync(await reader.GetAsync(apartments + "&transaction=rent&propertyUse=residential"));

        Hits(rentals).Should().Equal(postId);
        var hit = rentals.GetProperty("hits")[0];
        hit.GetProperty("externalUrl").GetString().Should().Be(url);
        var facts = hit.GetProperty("listing").GetProperty("nativeFacts");
        facts.GetProperty("unit").GetProperty("rooms").GetInt32().Should().Be(2);
        facts.GetProperty("unit").GetProperty("totalAreaM2").GetDecimal().Should().Be(61);
        facts.GetProperty("offers")[0].GetProperty("price").GetProperty("amount").GetDecimal().Should().Be(450);
        facts.GetProperty("place").GetProperty("district").GetString().Should().Be("Mirobod");
        Hits(await DataAsync(await reader.GetAsync(apartments + "&transaction=sale"))).Should().BeEmpty();
    }

    [Fact]
    public async Task ListingBrowse_ShouldKeepItsPagesAndTotals_InAPoolMixingListingsOtherKindsAndOtherTransactions()
    {
        string database = (await PostgresServer.SharedAsync()).NewDatabase("listing_browse");
        await using var collector = ScfdApiFixture.CreateHost(database);
        using var scope = collector.Services.CreateScope();
        var services = scope.ServiceProvider;
        var work = await RegisterAsync(services, embeddings: false);
        var start = new DateTimeOffset(2026, 10, 1, 9, 0, 0, TimeSpan.Zero);
        int hour = 0;

        // Each post is an hour newer than the one before, so a browse lists them newest first.
        async Task<Guid> SaveNextAsync(string name, ListingProjection? listing = null) =>
            (await SaveAsync(services, work with { Url = $"{work.Url}-{name}" }, $"Fixture {name}", $"The {name} post.",
                published: start.AddHours(++hour), listing: listing)).Post.Id;

        var rent = await SaveNextAsync("rent", Listing(ListingPropertyKind.Apartment, ListingTransaction.Rent));
        var commercialSale = await SaveNextAsync("commercial-sale", Listing(ListingPropertyKind.Apartment, ListingTransaction.Sale));
        var rentOrSale = await SaveNextAsync("rent-or-sale", Listing(ListingPropertyKind.Apartment, ListingTransaction.Sale) with
        {
            Offers = [new(Transaction: ListingTransaction.Sale), new(Transaction: ListingTransaction.Rent)],
        });
        var house = await SaveNextAsync("house", Listing(ListingPropertyKind.House, ListingTransaction.Rent));
        var answered = await SaveNextAsync("answered");
        var tagged = await SaveNextAsync("tagged");
        var staleTag = await SaveNextAsync("stale-tag");
        var untagged = await SaveNextAsync("untagged");
        var invalid = await SaveNextAsync("invalid", Listing(ListingPropertyKind.Apartment, ListingTransaction.Rent));
        var staleAnswer = await SaveNextAsync("stale-answer");
        var office = await SaveNextAsync("office");
        var birBir = await SaveNextAsync("birbir");
        var duplicate = await SaveNextAsync("duplicate", Listing(ListingPropertyKind.Apartment, ListingTransaction.Sale));

        // Native and BirBir facts outrank an answer; an answer or tag keyed to older content does not apply; the duplicate
        // shares the rental's publisher, so a browse keeps whichever of the two it matches, the newer one when both.
        var answers = new Dictionary<Guid, string>
        {
            [rent] = """{"propertyKind":"house","offerType":"sale"}""",
            [commercialSale] = """{"propertyKind":"apartment","offerType":"sale","space":{"use":"commercial"}}""",
            [answered] = """{"propertyKind":"apartment","offerType":"rent-or-sale"}""",
            [tagged] = """{"propertyKind":"apartment","offerType":"rent"}""",
            [staleTag] = """{"propertyKind":"apartment","offerType":"rent"}""",
            [untagged] = """{"propertyKind":"apartment","offerType":"rent"}""",
            [invalid] = """{"propertyKind":"apartment","offerType":"rent","invalid":"not-a-listing"}""",
            [staleAnswer] = """{"propertyKind":"apartment","offerType":"rent"}""",
            [office] = """{"propertyKind":"commercial","offerType":"rent","space":{"commercialKind":"office"}}""",
            [birBir] = """{"propertyKind":"room","offerType":"sale"}""",
        };
        await using (var db = new NpgsqlConnection(database))
        {
            await db.OpenAsync();
            string hash = PostTagsContent.SqlHash("p.base");
            await using var setup = new NpgsqlCommand($$"""
                UPDATE scfd.posts SET kind = 'listing' WHERE id = ANY(@listingKind);
                UPDATE scfd.posts SET base = base || jsonb_build_object('extras', coalesce(base->'extras', '{}') || jsonb_build_object(
                    'source', jsonb_build_object('schema', 'birbir.ad.v1',
                        'fields', jsonb_build_object('propertyType', 'apartment', 'transaction', 'rent'))))
                WHERE id = @birBir;
                UPDATE scfd.posts SET base = jsonb_set(base, '{tags}',
                    base->'tags' || jsonb_build_array(jsonb_set(base->'tags'->0, '{tag}', '"deal:fast"')))
                WHERE id = ANY(@fast);
                INSERT INTO scfd.post_extractions (post_id, content_hash, use_case, revision, role, status, answer,
                    created_at, updated_at)
                SELECT p.id, CASE WHEN p.id = @staleAnswer THEN sha256('older content'::bytea) ELSE {{hash}} END,
                    'extract-listing', p.revision, 'announcement', 'done', a.answer::jsonb, now(), now()
                FROM scfd.posts p JOIN unnest(@answered, @answers) AS a(post, answer) ON a.post = p.id;
                INSERT INTO scfd.post_tags (post_id, content_hash, revision, subject_type, timeframe, status, created_at)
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

        string inContainer = "?";
        await BrowseAsync($"apartments/search{inContainer}", duplicate, birBir, tagged, answered, rentOrSale, commercialSale);
        await BrowseAsync($"apartments/search{inContainer}&transaction=rent", birBir, tagged, answered, rentOrSale, rent);
        await BrowseAsync($"apartments/search{inContainer}&transaction=sale", duplicate, answered, rentOrSale, commercialSale);
        await BrowseAsync($"apartments/search{inContainer}&propertyUse=residential", duplicate, birBir, tagged, answered, rentOrSale);
        await BrowseAsync($"apartments/search{inContainer}&propertyUse=commercial", commercialSale);
        await BrowseAsync($"apartments/search{inContainer}&tag=deal:fast", birBir, rentOrSale);
        await BrowseAsync($"houses/search{inContainer}", house);
        await BrowseAsync($"offices/search{inContainer}", office);
        await BrowseAsync($"rooms/search{inContainer}");
        var commercial = await BrowseAsync($"commercial/search{inContainer}", office, commercialSale);

        var facts = commercial.GetProperty("hits").EnumerateArray().Select(hit => hit.GetProperty("listing")).Select(listing =>
            $"{listing.GetProperty("type").GetString()}|{listing.GetProperty("propertyUse").GetString()}|"
            + string.Join(',', listing.GetProperty("transactions").EnumerateArray().Select(item => item.GetString())));
        facts.Should().Equal("office|commercial|rent", "apartment|commercial|sale");

        var first = await DataAsync(await reader.GetAsync($"/api/apartments/search{inContainer}&transaction=rent&pageSize=2"));
        string saved = $"apartments/search{inContainer}&searchId={first.GetProperty("searchId").GetGuid()}&pageToken=";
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

    private static ListingProjection Listing(ListingPropertyKind kind, ListingTransaction transaction) => new()
    {
        Property = new(kind),
        Unit = new(Rooms: 2),
        Offers = [new(Transaction: transaction)],
        Mapping = new("test-listing", null, "test@1"),
    };

    [Fact]
    public async Task Search_ShouldRankCurrentPostsWithOriginalLinks()
    {
        using var scope = fixture.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var work = await RegisterAsync(services, embeddings: false);
        var other = await RegisterAsync(services, embeddings: false);
        var saved = await SaveAsync(services, work, "Текстильная выставка", "Ремесленники представят ткани в Ташкенте.");
        var otherPost = await SaveAsync(services, other, "Выставка", "Другая выставка в Ташкенте.");
        var registry = services.GetRequiredService<IRegistrationBroker>();
        string key = (await registry.IssueApiKeyAsync(work.TenantId,
            new ApiKeyIssue { Name = "Search reader", Scopes = ["posts:read"] })).ValueOrThrow().Secret;
        using var reader = fixture.CreateClient(key);
        using var anonymous = fixture.CreateClient();

        (await anonymous.GetAsync($"/api/post-sources/available")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var choices = await DataAsync(await reader.GetAsync($"/api/post-sources/available"));

        choices.GetProperty("postSources").EnumerateArray().Select(choice => choice.GetProperty("id").GetGuid()).Should().Contain(work.PostSourceId);

        var details = await DataAsync(await reader.GetAsync(PostRouteConstants.ById(saved.Post.Id)));

        details.GetProperty("id").GetGuid().Should().Be(saved.Post.Id);
        (await reader.GetAsync(PostRouteConstants.ById(otherPost.Post.Id))).StatusCode.Should().Be(HttpStatusCode.OK, "one shared pool");

        // The pool holds the other source's post too: the ranked page is this source's own.
        var request = Request(work, "выставка") with { PostSourceFilter = new() { IncludePostSourceIds = [work.PostSourceId] } };
        (await SearchAsync(anonymous, request)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await SearchAsync(reader, request with { PageSize = 0 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(reader, request with { PageSize = 501 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(reader, request with { PageToken = -1 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(reader, request with { PageToken = 1 })).StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var data = await DataAsync(await SearchAsync(reader, request with { Kind = PostSearchKind.Event, Tag = "topic:textile" },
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
        data.GetProperty("method").GetProperty("mode").GetString().Should().Be("text");

        var savedPage = new PostSearchQuery
        {
            
            SearchId = data.GetProperty("searchId").GetGuid(),
            PageSize = data.GetProperty("pageSize").GetInt32(),
        };

        (await SearchAsync(reader, savedPage with { Mode = PostSearchMode.Text })).StatusCode.Should().Be(HttpStatusCode.BadRequest);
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
        (await reader.GetAsync($"/api/_test/post-search?searchText=exhibition&kind=unrecognized"))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        await SaveAsync(services, work, "Керамическая мастерская", "Мастера покажут гончарный круг.");

        (await DataAsync(await SearchAsync(reader, request))).GetProperty("hits").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Search_ShouldIntersectPostSourceAndPublisherFiltersAndPreferExactTitles()
    {
        using var scope = fixture.Host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var first = await RegisterAsync(services, embeddings: false);
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var second = await RegisterPostSourceAsync(registry, first.TenantId, authority: 50);
        var third = await RegisterPostSourceAsync(registry, first.TenantId, authority: 50);
        var publisher = (await registry.DeclarePostPublisherAsync(new PostPublisherDeclaration
            { Key = "arts_publisher", Name = "Arts publisher" })).ValueOrThrow();
        (await registry.UpdatePostSourceAsync(first.PostSourceId, new PostSourceUpdate { PostPublisherId = publisher.Id })).ValueOrThrow();
        (await registry.UpdatePostSourceAsync(second.PostSourceId, new PostSourceUpdate { PostPublisherId = publisher.Id })).ValueOrThrow();
        await SaveAsync(services, first, "Art Bazaar", "Meet the woodcarvers from Kokand.");
        await SaveAsync(services, second, "Art Bazaar program", "Prints made by learners in the city museum.");
        await SaveAsync(services, third, "Textile art in Samarkand", "Visit the bazaar to see silk demonstrations.");

        using var admin = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var request = Request(first, "art bazaar");
        var unfiltered = (await DataAsync(await SearchAsync(admin, request))).GetProperty("hits");

        unfiltered.GetArrayLength().Should().Be(3);
        unfiltered[0].GetProperty("postSourceId").GetGuid().Should().Be(first.PostSourceId);
        unfiltered[0].GetProperty("closeness").GetDouble().Should().Be(1);
        unfiltered[1].GetProperty("postSourceId").GetGuid().Should().Be(second.PostSourceId);

        var intersection = request with
        {
            PostSourceFilter = new() { IncludePostPublisherIds = [publisher.Id], IncludePostSourceIds = [first.PostSourceId, third.PostSourceId] },
        };
        var matching = await DataAsync(await SearchAsync(admin, intersection));
        matching.GetProperty("hits").GetArrayLength().Should().Be(1);

        var reordered = intersection with
        {
            PostSourceFilter = intersection.PostSourceFilter with { IncludePostSourceIds = [third.PostSourceId, first.PostSourceId, third.PostSourceId] },
        };
        (await DataAsync(await SearchAsync(admin, reordered))).GetProperty("searchId").GetGuid()
            .Should().Be(matching.GetProperty("searchId").GetGuid());

        var exclusion = request with { PostSourceFilter = new() { IncludePostPublisherIds = [publisher.Id], ExcludePostSourceIds = [second.PostSourceId] } };
        var filtered = (await DataAsync(await SearchAsync(admin, exclusion))).GetProperty("hits");

        filtered.GetArrayLength().Should().Be(1);
        filtered[0].GetProperty("postSourceId").GetGuid().Should().Be(first.PostSourceId);

        var excludedPublisher = request with { PostSourceFilter = new() { ExcludePostPublisherIds = [publisher.Id] } };
        (await DataAsync(await SearchAsync(admin, excludedPublisher))).GetProperty("hits")[0].GetProperty("postSourceId").GetGuid()
            .Should().Be(third.PostSourceId);
        (await SearchAsync(admin, intersection with { PostSourceFilter = intersection.PostSourceFilter with { ExcludePostSourceIds = [first.PostSourceId] } }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SearchAsync(admin, intersection with { PostSourceFilter = intersection.PostSourceFilter with { ExcludePostPublisherIds = [publisher.Id] } }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Search_ShouldFilterAndSortByOneDateRangeIncludingOverlappingEvents()
    {
        string database = (await PostgresServer.SharedAsync()).NewDatabase("search_dates");
        await using var host = ScfdApiFixture.CreateHost(database);
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var source = await RegisterAsync(services, embeddings: false);
        var start = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
        var saturday = new DateOnly(2026, 10, 17);
        var single = await SaveAsync(services, source, "Studio bazaar", "Silversmiths present new work in the gallery.",
            published: start.AddDays(1), dates: [new() { Role = DateRole.Start, Value = "2026-10-17", Precision = DatePrecision.Day }]);
        host.Clock.Advance(TimeSpan.FromDays(1));
        var ongoing = await SaveAsync(services, source with { Url = source.Url + "/ongoing" }, "Studio bazaar week", "Meet seven visiting artists.",
            published: start, dates:
            [
                new() { Role = DateRole.Start, Value = "2026-10-13", Precision = DatePrecision.Day },
                new() { Role = DateRole.End, Value = "2026-10-19", Precision = DatePrecision.Day },
            ]);
        host.Clock.Advance(TimeSpan.FromDays(1));
        var monthwide = await SaveAsync(services, source with { Url = source.Url + "/november" }, "November studio bazaar", "Tickets are available from the curator.",
            published: start.AddDays(2), dates: [new() { Role = DateRole.Start, Value = "2026-11", Precision = DatePrecision.Month }]);
        var fallback = await SaveAsync(services, source with { Url = source.Url + "/extracted" }, "Studio bazaar ceramic edition", "Shows on 23 September and 18–20 October.",
            dates: [new() { Role = DateRole.Start, Value = "--09-23", Precision = DatePrecision.Day }]);
        var request = Request(source, "studio bazaar");

        var post = await DataAsync(await SearchAsync(admin, request with
        {
            DateFilter = new(PostSearchDateType.PostDate, DateOnly.FromDateTime(start.DateTime), DateOnly.FromDateTime(start.AddDays(1).DateTime)),
        }));

        post.GetProperty("method").GetProperty("sortBy").GetString().Should().Be("postDate");
        Hits(post).Should().Equal(single.Post.Id, ongoing.Post.Id);

        var postFollowUpCapture = await DataAsync(await SearchAsync(admin, request with
        {
            DateFilter = new(PostSearchDateType.CollectedDate, DateOnly.FromDateTime(single.Post.FirstSeenAtUtc.UtcDateTime),
                DateOnly.FromDateTime(ongoing.Post.FirstSeenAtUtc.UtcDateTime)),
        }));

        postFollowUpCapture.GetProperty("method").GetProperty("sortBy").GetString().Should().Be("collectedDate");
        Hits(postFollowUpCapture).Should().Equal(ongoing.Post.Id, single.Post.Id);

        var eventPage = await SearchAsync(admin, request with { DateFilter = new(PostSearchDateType.EventDate, saturday, saturday), PageSize = 1 });

        (eventPage.Headers.CacheControl?.NoStore).Should().BeTrue();

        var events = await DataAsync(eventPage);

        events.GetProperty("method").GetProperty("sortBy").GetString().Should().Be("eventDate");
        Hits(events).Should().Equal(ongoing.Post.Id);
        var next = new PostSearchQuery
        {
            
            SearchId = events.GetProperty("searchId").GetGuid(),
            PageToken = events.GetProperty("nextPageToken").GetInt32(),
            PageSize = events.GetProperty("pageSize").GetInt32(),
        };

        await using var db = new NpgsqlConnection(database);
        await db.OpenAsync();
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
                '{"occurrences":[{"starts":"2026-09-23","certainty":"stated"},
                {"starts":"2026-10-18","ends":"2026-10-20","certainty":"stated"}]}'::jsonb, now(), now()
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

    private static IEnumerable<Guid> Hits(JsonElement data) =>
        data.GetProperty("hits").EnumerateArray().Select(hit => hit.GetProperty("postId").GetGuid());

    [Fact]
    public async Task Index_ShouldReuseUnchangedVectorsAndExcludeOldContentAndIneligiblePostSources()
    {
        var provider = new SearchEmbeddings();
        await using var host = ScfdApiFixture.CreateHost((await PostgresServer.SharedAsync()).NewDatabase("search_vectors"),
            services: rules => rules.AddSingleton<IPostSearchEmbeddings>(provider));
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var work = await RegisterAsync(services, embeddings: true);
        await SaveAsync(services, work, "Ceramics workshop", "Learn to work with clay.");
        var request = Request(work, "pottery") with { Mode = PostSearchMode.Vector };

        (await DataAsync(await SearchAsync(admin, request))).GetProperty("hits").GetArrayLength().Should().Be(0);
        provider.Calls.Should().Be(0);
        var index = "/api/_test/post-search/index";
        (await DataAsync(await admin.PostAsync(index, null))).GetProperty("indexed").GetInt32().Should().Be(1);
        (await DataAsync(await admin.PostAsync(index, null))).GetProperty("considered").GetInt32().Should().Be(0);

        int callsAfterIndex = provider.Calls;
        (await DataAsync(await SearchAsync(admin, request with { Mode = null }))).GetProperty("hits").GetArrayLength().Should().Be(0);
        provider.Calls.Should().Be(callsAfterIndex);

        var afterIndex = await DataAsync(await SearchAsync(admin, request));
        afterIndex.GetProperty("hits").GetArrayLength().Should().Be(1);

        int callsAfterSearch = provider.Calls;
        (await DataAsync(await SearchAsync(admin, request))).GetProperty("searchId").GetGuid()
            .Should().Be(afterIndex.GetProperty("searchId").GetGuid());
        provider.Calls.Should().Be(callsAfterSearch);

        var result = await DataAsync(await SearchAsync(admin, request with
            { DateFilter = new(PostSearchDateType.CollectedDate, End: DateOnly.FromDateTime(host.Clock.GetUtcNow().UtcDateTime)) }));
        var method = result.GetProperty("method");
        method.GetProperty("ranking").GetString().Should().Be("cosineSimilarity");
        method.GetProperty("sortBy").GetString().Should().Be("collectedDate");
        method.GetProperty("models")[0].GetProperty("provider").GetString().Should().Be("fixture");
        method.GetProperty("models")[0].GetProperty("model").GetString().Should().Be("shape");
        result.GetProperty("hits").GetArrayLength().Should().Be(1);
        result.GetProperty("hits")[0].GetProperty("closeness").GetDouble().Should().Be(1);

        await SaveAsync(services, work, "Watercolor workshop", "Learn to paint landscapes.");

        (await DataAsync(await SearchAsync(admin, request))).GetProperty("hits").GetArrayLength().Should().Be(0);
        (await DataAsync(await admin.PostAsync(index, null))).GetProperty("indexed").GetInt32().Should().Be(1);

        (await services.GetRequiredService<IRegistrationBroker>().UpdatePostSourceAsync(work.PostSourceId,
            new PostSourceUpdate { ModelProcessing = ModelProcessingMode.Off })).ValueOrThrow();
        int callsBeforeOffSearch = provider.Calls;
        var off = await DataAsync(await SearchAsync(admin, Request(work, "watercolor")));

        off.GetProperty("hits").GetArrayLength().Should().Be(1);
        (await DataAsync(await SearchAsync(admin, request with { SearchText = "painting" }))).GetProperty("hits").GetArrayLength().Should().Be(0);
        provider.Calls.Should().Be(callsBeforeOffSearch);
    }

    [Fact]
    public async Task Index_ShouldBeForbidden_WhenTheInstanceTurnsEmbeddingsOff()
    {
        var provider = new SearchEmbeddings();
        await using var host = ScfdApiFixture.CreateHost((await PostgresServer.SharedAsync()).NewDatabase("search_vectors_off"),
            services: rules =>
            {
                rules.AddSingleton<IPostSearchEmbeddings>(provider);
                rules.Configure<WoW.Two.Sdk.Beta.Be.Scfd.Module.ScfdModuleOptions>(options => options.EmbeddingsEnabled = false);
            });
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);

        (await admin.PostAsync("/api/_test/post-search/index", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        provider.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Answer_ShouldReturnVerifiedCitationTargetsAndSkipTheModelWithoutEligibleEvidence()
    {
        var caller = new ScriptedAiModelCaller();
        await using var host = ScfdApiFixture.CreateHost((await PostgresServer.SharedAsync()).NewDatabase("search_answer"),
            new Dictionary<string, string?>
            {
                ["Scfd:Processing:Ai:Enabled"] = "true",
                ["Scfd:Search:AnswersEnabled"] = "true",
            }, services => services.AddSingleton<IAiModelCaller>(caller));
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var work = await RegisterAsync(services, embeddings: false);
        await SaveAsync(services, work, "Ceramics workshop", "The ceramics workshop takes place on 14 December.");
        await PostSearchPrompt.EnsureAsync(services.GetRequiredService<IPromptsBroker>(), PostTagsConstants.DefaultModel, CancellationToken.None);
        var request = Request(work, "When is the ceramics workshop?") with { Mode = PostSearchMode.Ai, IncludeAnswer = true };

        var ranked = ScriptedAiModelCaller.Answer("""{"scores":[{"id":1,"score":95}]}""");
        caller.Enqueue(ranked, ScriptedAiModelCaller.Answer("""{"claims":[{"text":"The workshop is on 14 December.","citations":[1]}]}"""));
        var answer = (await DataAsync(await SearchAsync(admin, request))).GetProperty("answer");

        answer.GetProperty("claims")[0].GetProperty("citations")[0].GetInt32().Should().Be(1);
        answer.GetProperty("evidence")[0].GetProperty("externalUrl").GetString().Should().Be(work.Url);

        caller.Enqueue(ScriptedAiModelCaller.Answer("""{"claims":[{"text":"A claim.","citations":[999]}]}"""));
        (await SearchAsync(admin, request)).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        caller.Requests.Should().HaveCount(3);
        caller.Requests[^1].User.Should().StartWith("Question:");

        (await services.GetRequiredService<IRegistrationBroker>().UpdatePostSourceAsync(work.PostSourceId,
            new PostSourceUpdate { ModelProcessing = ModelProcessingMode.Off })).ValueOrThrow();
        var insufficient = (await DataAsync(await SearchAsync(admin, request))).GetProperty("answer");

        insufficient.GetProperty("claims").GetArrayLength().Should().Be(0);
        insufficient.GetProperty("evidence").GetArrayLength().Should().Be(0);
        caller.Requests.Should().HaveCount(3);
    }

    [Fact]
    public async Task AiSearch_ShouldReuseEquivalentRequestsUntilThePromptOrReuseWindowChanges()
    {
        var caller = new ScriptedAiModelCaller { Respond = ScoreBatch };
        await using var host = ScfdApiFixture.CreateHost((await PostgresServer.SharedAsync()).NewDatabase("search_reuse"),
            new Dictionary<string, string?>
            {
                ["Scfd:Processing:Ai:Enabled"] = "true",
                ["Scfd:Search:AnswersEnabled"] = "true",
            }, services => services.AddSingleton<IAiModelCaller>(caller));
        using var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;
        var source = await RegisterAsync(services, embeddings: false);
        await SaveAsync(services, source, "Ceramics workshop", "Learn to work with clay.");
        await PostSearchPrompt.EnsureAsync(services.GetRequiredService<IPromptsBroker>(), PostTagsConstants.DefaultModel, CancellationToken.None);
        var request = Request(source, "ceramics workshop") with { Mode = PostSearchMode.Ai };

        var first = await DataAsync(await SearchAsync(admin, request));
        var firstId = first.GetProperty("searchId").GetGuid();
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
        string database = (await PostgresServer.SharedAsync()).NewDatabase("search_pages");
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
            var source = await RegisterAsync(scope.ServiceProvider, embeddings: false);
            await SeedSearchMatchesAsync(database, source, 517);
            await PostSearchPrompt.EnsureAsync(scope.ServiceProvider.GetRequiredService<IPromptsBroker>(),
                PostTagsConstants.DefaultModel, CancellationToken.None);

            var request = Request(source, "catalog result") with
            {
                Mode = PostSearchMode.Ai, PageSize = 500,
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
            method.GetProperty("sortBy").GetString().Should().Be(sortByDate ? "postDate" : "relevance");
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

    private static async Task SeedSearchMatchesAsync(string database, SearchPostSource source, int count)
    {
        await using var db = new NpgsqlConnection(database);
        await db.OpenAsync();
        await using var insert = new NpgsqlCommand("""
            WITH sample AS MATERIALIZED (
                SELECT i, gen_random_uuid() AS post_id, gen_random_uuid() AS link_id, @url || '/' || i AS url
                FROM generate_series(1, @count) i
            ), posts AS (
                INSERT INTO scfd.posts (id, kind, state_since, first_seen_at, last_changed_at, published_at, base, field_prov)
                SELECT post_id, 'event', now(), now(), now(), now() + i * interval '1 second',
                    jsonb_build_object('title', 'Catalog result ' || lpad(i::text, 4, '0'), 'text', 'Review this event.',
                        'extraction', jsonb_build_object('normVersion', 'test@1', 'rulesVersion', 'test@1')),
                    jsonb_build_object('title', link_id::text, 'text', link_id::text)
                FROM sample RETURNING id
            )
            INSERT INTO scfd.post_links (id, post_source_id, post_id, external_key, url, url_key,
                state_since, first_seen_at, last_changed_at)
            SELECT link_id, @source, post_id, url, url, decode(md5(url), 'hex'), now(), now(), now()
            FROM sample JOIN posts ON id = post_id
            """, db);
        insert.Parameters.AddWithValue("count", count);
        insert.Parameters.AddWithValue("source", source.PostSourceId);
        insert.Parameters.AddWithValue("url", source.Url);
        (await insert.ExecuteNonQueryAsync()).Should().Be(count);
    }

    private static PostSearchQuery Request(SearchPostSource source, string text) =>
        new() { SearchText = text, PageSize = 5 };

    private static Task<HttpResponseMessage> SearchAsync(HttpClient client, PostSearchQuery query, bool omitPageSize = false,
        bool omitPageToken = false)
    {
        var model = JsonSerializer.SerializeToElement(query, WoW.Two.Sdk.Beta.Be.Foundation.Serialization.JsonOptionsConstants.Default);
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
                    foreach (var parameter in QueryParameters(field.Value, field.Name == "postSourceFilter" ? "" : name + "."))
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

    private static async Task<JsonElement> DataAsync(HttpResponseMessage response)
    {
        using (response)
        {
            response.IsSuccessStatusCode.Should().BeTrue(await response.Content.ReadAsStringAsync());

            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data");
        }
    }

    private static async Task<SearchPostSource> RegisterAsync(IServiceProvider services, bool embeddings)
    {
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var slug = $"search-{Guid.NewGuid():N}";
        var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = slug, Name = "Search fixture" })).ValueOrThrow();
        return await RegisterPostSourceAsync(registry, tenant.Id, authority: 50);
    }

    private static async Task<SearchPostSource> RegisterPostSourceAsync(IRegistrationBroker registry, Guid tenantId, short authority)
    {
        var host = $"search-{Guid.NewGuid():N}.example";
        var source = (await registry.RegisterPostSourceAsync(new PostSourceRegistration
        {
            Family = PostSourceFamily.Site, Handle = host, Authority = authority,
            Posture = PostSourcePosture.OwnFetch,
        })).ValueOrThrow();

        return new(tenantId, source.Id, $"https://{host}/events/post");
    }

    private static async Task<CaptureSaveResult> SaveAsync(IServiceProvider services, SearchPostSource source, string title, string text,
        string? originKey = null, DateTimeOffset? published = null, IReadOnlyList<PostDate>? dates = null,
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
            Kind = listing is null ? PostKind.Event : PostKind.Listing, Title = title, Text = text, Dates = dates ?? [],
            Extras = listing is null ? new Dictionary<string, JsonElement>() :
                new Dictionary<string, JsonElement> { ["listing"] = listing.ToJson() },
            Tags = [new PostTag { Tag = "topic:textile", Tier = ExtractionTier.Rules }],
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };

        return (await services.GetRequiredService<IPostBroker>().SaveCaptureAsync(source.PostSourceId, null, capture, envelope))
            .ValueOrThrow();
    }

    private sealed record SearchPostSource(Guid TenantId, Guid PostSourceId, string Url);

    private sealed class SearchEmbeddings : IPostSearchEmbeddings
    {
        public int Calls { get; private set; }
        public string Provider => "fixture";
        public string Model => "shape";

        public Task<IReadOnlyList<ReadOnlyMemory<float>>> GenerateAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<ReadOnlyMemory<float>>>(inputs.Select(input =>
                (ReadOnlyMemory<float>)(input.Contains("ceramics", StringComparison.OrdinalIgnoreCase)
                    || input.Contains("pottery", StringComparison.OrdinalIgnoreCase) ? new float[] { 1, 0 } : new float[] { 0, 1 })).ToArray());
        }
    }
}
