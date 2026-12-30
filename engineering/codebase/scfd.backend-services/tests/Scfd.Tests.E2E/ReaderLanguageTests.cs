using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Localization;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using static Scfd.Tests.Shared.ApiResponses;

namespace Scfd.Tests.E2E;

/// <summary>Each group of texts the API answers, in the language the caller asks for and in the same field.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class ReaderLanguageTests(ScfdApiFixture fixture)
{
    /// <summary>Gets what a caller asks for, beside the language the answer is in.</summary>
    public static TheoryData<string?, string> Readers => new()
    {
        { "ru", "ru" }, { "uz", "uz" }, { "uz-Cyrl", "uz" }, { "de", "en" }, { null, "en" },
    };

    [Theory]
    [MemberData(nameof(Readers))]
    public async Task Publishers_ShouldBeDescribedInTheReadersLanguage_WhenTheirPackageDeclaresIt(string? asked, string language)
    {
        using var client = Reader(asked);

        var olx = Items(await ReadAsync(client, "/api/content-publishers", language)).Single(publisher => Text(publisher, "key") == "olx_uz");

        Text(olx, "name").Should().Be("OLX", "a name is not translated");
        Text(olx, "description").Should().Be(language switch
        {
            "ru" => "OLX Uzbekistan — площадка объявлений; источник читает её открытые категории и результаты поиска.",
            "uz" => await StoredAsync("SELECT t.description FROM scfd.content_publisher_texts t JOIN scfd.content_publishers p"
                + " ON p.id = t.content_publisher_id WHERE p.key = 'olx_uz' AND t.language = 'uz'"),
            _ => await StoredAsync("SELECT description FROM scfd.content_publishers WHERE key = 'olx_uz'"),
        });
    }

    [Theory]
    [MemberData(nameof(Readers))]
    public async Task Capabilities_ShouldAnswerMessageSectionsFiltersAndSchemaTexts_InTheReadersLanguage(string? asked, string language)
    {
        using var client = Reader(asked);

        var afisha = await ReadAsync(client, $"/api/content-sources/{await SourceIdAsync("afisha_website")}/capabilities", language);
        var olx = await ReadAsync(client, $"/api/content-sources/{await SourceIdAsync("olx_uz_website")}/capabilities", language);

        var configuration = afisha.GetProperty("configuration");
        Text(configuration, "displayName").Should().Be("Afisha Uzbekistan");
        Text(configuration, "message").Should().Be(In(ContentSourceTexts.CheckedDuringRuns, language));
        Items(configuration.GetProperty("scopeSchema").GetProperty("sections")).Select(section => Text(section, "key") + ":" + Text(section, "label"))
            .Should().Contain("concerts:" + Concerts(language));
        var filter = Items(configuration.GetProperty("postFilters")).Single();
        Text(filter, "label").Should().Be(In(ContentSourceFilterTexts.PublisherCategory, language));
        Items(filter.GetProperty("options")).Select(option => Text(option, "value") + ":" + Text(option, "label")).Should().Contain("concerts:" + Concerts(language));
        Text(olx.GetProperty("configuration").GetProperty("sourceFieldsSchema").GetProperty("properties").GetProperty("fields")
            .GetProperty("properties").GetProperty("categoryPath"), "description").Should().Be(language switch
        {
            "ru" => "Путь опубликованной категории недвижимости.",
            "uz" => "E'lon qilingan ko'chmas mulk turkumining yo'li.",
            _ => "A published real-estate category path.",
        });
    }

    [Theory]
    [MemberData(nameof(Readers))]
    public async Task Posts_ShouldNameFacetsAndTheirCategory_InTheReadersLanguage(string? asked, string language)
    {
        using var operators = Reader(null);
        var sourceId = await SourceIdAsync("afisha_website");
        var post = await CaptureAsync(operators, sourceId, "https://www.afisha.uz/ru/concerts/2026/12/29/" + Guid.NewGuid().ToString("N"));
        await TagAsync(post);
        using var client = Reader(asked);

        var posts = await ReadAsync(client, $"/api/content-sources/{sourceId}/posts/query", language, "{}");
        var processed = await ReadAsync(client, $"/api/content-sources/{sourceId}/processed/query", language, "{}");
        var single = await ReadAsync(client, $"/api/content-sources/{sourceId}/processed/{post}", language);

        var listed = Items(posts.GetProperty("items")).Single(item => Text(item, "postId") == post);
        Text(listed, "publisherCategory").Should().Be(Concerts(language));
        Text(listed, "publisherCategoryKey").Should().Be("concerts", "a key never follows the reader");
        foreach (var page in new[] { posts, processed })
        {
            var type = Items(page.GetProperty("facets")).Single(facet => Text(facet, "key") == "type");
            Text(type, "label").Should().Be(language switch { "ru" => "Тип", "uz" => "Turi", _ => "Type" });
            Text(Items(type.GetProperty("options")).Single(option => Text(option, "value") == "event"), "label")
                .Should().Be(language switch { "ru" => "Мероприятие", "uz" => "Tadbir", _ => "Event" });
        }

        foreach (var item in new[] { Items(processed.GetProperty("items")).Single(item => Text(item, "postId") == post), single.GetProperty("post") })
        {
            Items(item.GetProperty("tags").GetProperty("domains")).Select(domain => Text(domain, "key") + ":" + Text(domain, "label")).Should().Equal(
                "style-fashion/womens-fashion:" + (language switch { "ru" => "Женская мода", "uz" => "Ayollar modasi", _ => "Women's Fashion" }),
                "of-no-taxonomy:of-no-taxonomy");
        }
    }

    [Theory]
    [MemberData(nameof(Readers))]
    public async Task Stages_ShouldNameTheirProcessorsAndSection_InTheReadersLanguage(string? asked, string language)
    {
        using var client = Reader(asked);
        var pipeline = await StoredAsync("SELECT id::text FROM scfd.pipelines WHERE target_key = 'concerts'"
            + " UNION ALL SELECT id::text FROM scfd.pipelines WHERE target_key = 'fashion' LIMIT 1");

        var stages = Items(await ReadAsync(client, $"/api/pipelines/{pipeline}/stages", language)).ToArray();

        Text(stages.Single(stage => Text(stage, "type") == "postContentProcessing").GetProperty("processorLabels"), "saved-reading@1")
            .Should().Be(language switch { "ru" => "Сохранённые данные", "uz" => "Saqlangan ma'lumotlar", _ => "Saved reading" });
        Text(stages.Single(stage => Text(stage, "type") == "postPreviewCapture").GetProperty("catalog"), "label")
            .Should().BeOneOf(language switch { "ru" => ["Мода", "Концерты"], "uz" => ["Moda", "Konsertlar"], _ => ["Fashion", "Concerts"] });
    }

    [Theory]
    [MemberData(nameof(Readers))]
    public async Task Subjects_ShouldNameTheirPrimaryDomain_InTheReadersLanguage(string? asked, string language)
    {
        using var client = Reader(asked);
        var name = "Label " + Guid.NewGuid().ToString("N");
        var known = await SubjectAsync(name, "style-fashion/womens-fashion");
        var retired = await SubjectAsync(name, "of-no-taxonomy");

        var found = Items((await ReadAsync(client, $"/api/subjects?q={Uri.EscapeDataString(name)}", language)).GetProperty("data")).ToArray();
        var single = await ReadAsync(client, $"/api/subjects/{known}", language);

        string label = language switch { "ru" => "Женская мода", "uz" => "Ayollar modasi", _ => "Women's Fashion" };
        found.ToDictionary(subject => Text(subject, "id"), subject => Text(subject, "primaryDomain") + ":" + Text(subject, "primaryDomainLabel"))
            .Should().BeEquivalentTo(new Dictionary<string, string>
            {
                [known] = "style-fashion/womens-fashion:" + label,
                [retired] = "of-no-taxonomy:of-no-taxonomy",
            });
        (Text(single, "primaryDomain"), Text(single, "primaryDomainLabel")).Should().Be(("style-fashion/womens-fashion", label));
    }

    [Fact]
    public async Task ETag_ShouldNeverConfirmAnAnswerInAnotherLanguage_WhenTheReaderChanges()
    {
        await using var host = ScfdApiFixture.CreateHost(
            fixture.Host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"]!,
            new Dictionary<string, string?> { ["ConditionalRequests:Enabled"] = "true" });
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        async Task<HttpResponseMessage> GetAsync(string? language, EntityTagHeaderValue? known)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/content-publishers");
            if (language is not null)
                request.Headers.TryAddWithoutValidation("Accept-Language", language).Should().BeTrue();
            if (known is not null)
                request.Headers.IfNoneMatch.Add(known);

            return await client.SendAsync(request);
        }

        using var english = await GetAsync(null, null);
        english.Headers.ETag.Should().NotBeNull("the host answers conditional requests here");
        using var russian = await GetAsync("ru", english.Headers.ETag);
        using var uzbek = await GetAsync("uz", russian.Headers.ETag);
        using var again = await GetAsync("ru", russian.Headers.ETag);

        (english.StatusCode, russian.StatusCode, uzbek.StatusCode, again.StatusCode)
            .Should().Be((HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.NotModified));
        new[] { english, russian, uzbek }.Select(answer => answer.Headers.ETag!.Tag).Should().OnlyHaveUniqueItems();
        new[] { english, russian, uzbek, again }.Should().OnlyContain(answer => answer.Headers.Vary.Contains("Accept-Language"));
        again.Content.Headers.ContentLanguage.Should().Equal("ru");
    }

    [Fact]
    public async Task Texts_ShouldStayEnglishWithNoLanguageNamed_WhenTranslationIsOff()
    {
        await using var host = ScfdApiFixture.CreateHost(
            fixture.Host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"]!,
            new Dictionary<string, string?> { ["Validation:Translation:Enabled"] = "false" });
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ScfdApiFixture.OperatorKey);
        client.DefaultRequestHeaders.Add("Accept-Language", "ru");

        using var response = await client.GetAsync("/api/content-publishers");

        Text(Items(await DataAsync(response)).Single(publisher => Text(publisher, "key") == "olx_uz"), "description")
            .Should().Be(await StoredAsync("SELECT description FROM scfd.content_publishers WHERE key = 'olx_uz'"));
        response.Content.Headers.ContentLanguage.Should().BeEmpty();
        response.Headers.Vary.Should().NotContain("Accept-Language");
    }

    private static string Concerts(string language) => language switch { "ru" => "Концерты", "uz" => "Konsertlar", _ => "Concerts" };

    private static string In(LocalizedText text, string language) => text.Translations.GetValueOrDefault(language) ?? text.Text;

    private static string Text(JsonElement value, string property) => value.GetProperty(property).GetString()!;

    private static IEnumerable<JsonElement> Items(JsonElement array) => array.EnumerateArray();

    private HttpClient Reader(string? acceptLanguage)
    {
        var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        if (acceptLanguage is not null)
            client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", acceptLanguage).Should().BeTrue();

        return client;
    }

    /// <summary>Reads an answer's data after checking that it names its language and varies by the reader's.</summary>
    private static async Task<JsonElement> ReadAsync(
        HttpClient client,
        string path,
        string language,
        string? body = null)
    {
        using var response = body is null
            ? await client.GetAsync(path)
            : await client.PostAsync(path, new StringContent(body, Encoding.UTF8, "application/json"));

        response.Content.Headers.ContentLanguage.Should().Equal(language);
        response.Headers.Vary.Should().Contain("Accept-Language");
        return await DataAsync(response);
    }

    private async Task<string> SourceIdAsync(string key) =>
        await StoredAsync($"SELECT id::text FROM scfd.content_sources WHERE key = '{key}'");

    private static async Task<string> CaptureAsync(
        HttpClient client,
        string sourceId,
        string url)
    {
        var captured = await DataAsync(await client.PostAsync("/api/posts/captures", new StringContent(JsonSerializer.Serialize(new
        {
            contentSourceId = sourceId,
            capture = new
            {
                externalKey = url, url, requestUrl = url, finalUrl = url, httpStatus = 200, capturedAtUtc = ScfdApiFixture.StartsAt,
                body = Convert.ToBase64String(Encoding.UTF8.GetBytes(url)), contentProjection = url, contentType = "text/plain",
            },
            envelope = new
            {
                schema = "wod.post.v1", type = "event", title = "Concert", text = "Concert",
                extraction = new { normVersion = "norm@1", rulesVersion = "rules@1" },
            },
        }), Encoding.UTF8, "application/json")));

        return captured.GetProperty("post").GetProperty("id").GetString()!;
    }

    /// <summary>Writes a tags answer that keeps one node of the taxonomy and one it no longer holds.</summary>
    private Task TagAsync(string post) => StoredAsync($$"""
        INSERT INTO scfd.post_tags (post_id, content_hash, revision, prompt_version, model, subject_type, domains, topics, about,
            timeframe_type, confidence, title_en, flags, status, created_at)
        SELECT p.id, sha256(convert_to(COALESCE(p.base->>'title','') || chr(31) || COALESCE(p.base->>'text',''), 'UTF8')), p.revision, 1,
            'anthropic/claude-haiku-5-5', 'event',
            '[{"node":"style-fashion/womens-fashion","primary":true},{"node":"of-no-taxonomy"}]', '{}', 'a concert', 'upcoming', 0.9, 'Concert', '[]', 'done', now()
        FROM scfd.posts p WHERE p.id = '{{post}}' RETURNING post_id::text
        """);

    private Task<string> SubjectAsync(string name, string domain) => StoredAsync($"""
        INSERT INTO scfd.subjects (id, subject_type, name, name_key, primary_domain, first_seen_at, last_seen_at, created_at, updated_at)
        VALUES (gen_random_uuid(), 'event', '{name}', lower('{name}'), '{domain}', now(), now(), now(), now()) RETURNING id::text
        """);

    private async Task<string> StoredAsync(string sql)
    {
        var configuration = fixture.Host.Services.GetRequiredService<IConfiguration>();
        await using var connection = new NpgsqlConnection(configuration["DatabaseSettings:ConnectionString"]);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        return (string)(await command.ExecuteScalarAsync())!;
    }
}
