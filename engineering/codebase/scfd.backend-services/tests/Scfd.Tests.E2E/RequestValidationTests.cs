using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AwesomeAssertions;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Web.ErrorTranslation;

namespace Scfd.Tests.E2E;

/// <summary>A refused body names each field, its code and its operands in the caller's language.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed partial class RequestValidationTests(ScfdApiFixture fixture)
{
    private const string Hourly = """{"type":"capture","modeType":"interval","every":"PT1H"}""";

    /// <summary>Each body with the path and code of its refused fields, divided by a bar, and one operand.</summary>
    public static TheoryData<string, string, string> Tenants => new()
    {
        { """{"slug":"","name":" "}""", "slug NotEmptyValidator|name NotEmptyValidator", "" },
        { """{"slug":"Bad Slug","name":"A"}""", "slug tenants.slug_malformed", "" },
        { $$"""{"slug":"{{new string('a', 64)}}","name":"A"}""", "slug MaximumLengthValidator", "MaxLength=63" },
        { """{"slug":"nul","name":"a\u0000"}""", "name StorableTextValidator", "" },
        { $$"""{"slug":"long","name":"{{new string('n', 201)}}"}""", "name MaximumLengthValidator", "MaxLength=200" },
    };

    [Theory]
    [MemberData(nameof(Tenants))]
    public Task Tenant_ShouldNameEachField_WhenItsBodyIsNotValid(
        string body,
        string fields,
        string operand) =>
        RefusesAsync(HttpMethod.Post, "/api/tenants", body, fields, operand);

    [Fact]
    public async Task ApiKey_ShouldNameEachField_AfterItsTenantIsFound()
    {
        var path = $"/api/tenants/{await TenantAsync()}/api-keys";

        await RefusesAsync(HttpMethod.Post, path, """{"name":"","scopes":["posts:read","zz"]}""", "name NotEmptyValidator|scopes[1] api_keys.scope_unknown", "Scope=zz", at: 1);
        await RefusesAsync(HttpMethod.Post, path, """{"name":"k","scopes":[]}""", "scopes api_keys.scopes_missing", "");
        await RefusesAsync(HttpMethod.Post, path, """{"name":"k","scopes":["posts:read"],"expiresAtUtc":"2020-01-01T00:00:00Z"}""", "expiresAtUtc api_keys.expiry_passed", "");

        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var unknown = await client.PostAsync($"/api/tenants/{Guid.NewGuid()}/api-keys", Json("""{"name":"","scopes":[]}"""));
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound, "the target is looked for before its input is judged");
    }

    /// <summary>The bodies a pipeline is refused for, without their source.</summary>
    public static TheoryData<string, string, string> Pipelines => new()
    {
        { Rows("""{"type":"capture","modeType":"interval","every":"PT1M"}"""), "schedules[0].every schedules.interval_too_short", "MinMinutes=5" },
        { Rows(Hourly, Hourly), "schedules[1].type schedules.type_repeated", "Type=work_types.capture" },
        { Rows("""{"type":"sweep","modeType":"interval","every":"PT1H"}"""), "schedules[0].type schedules.type_unschedulable", "Type=work_types.sweep" },
        { Rows(Hourly, "null"), "schedules[1] NotNullValidator", "" },
        { Rows("""{"type":"capture","modeType":"cron","cron":"99 9 * * *"}"""), "schedules[0].cron schedules.cron_unreadable", "Kind=work_types.capture" },
        { Rows("""{"type":"capture","modeType":"interval","every":"PT1H","timeZone":"Mars/Olympus"}"""),
            "schedules[0].timeZone schedules.time_zone_unknown", "TimeZone=Mars/Olympus" },
        { Rows("""{"type":"postFollowUpCapture","modeType":"interval","every":"PT1H","stage":{"batchSize":501}}"""),
            "schedules[0].stage.batchSize schedules.follow_up_batch_out_of_range", "To=500" },
        { """{"limits":{"maxPages":101,"maxBytes":0}}""", "limits.maxPages pipelines.max_pages_out_of_range|limits.maxBytes pipelines.run_budget_not_positive", "To=100" },
        { """{"steps":{"Has Space":{},"detail":{"lane":"Lane One"}}}""",
            "steps[Has Space] pipelines.step_key_malformed|steps[detail].lane pipelines.step_lane_malformed", "Step=Has Space" },
        { """{"scope":{"url":"ftp://a.example"},"name":" "}""", "name NotEmptyValidator|scope.url pipelines.scope_url_malformed", "" },
        { """{"scope":{"parameters":{"url":"x"}}}""", "scope.parameters[url] pipelines.scope_parameter_reserved", "" },
        { "{\"scope\":{\"parameters\":{\"q\":\"" + new string('v', 2000) + "\"}}}", "scope pipelines.scope_too_long", "MaxLength=2000" },
    };

    [Theory]
    [MemberData(nameof(Pipelines))]
    public Task Pipeline_ShouldNameEachField_WhenItsBodyIsNotValid(
        string body,
        string fields,
        string operand)
    {
        var declaration = JsonNode.Parse(body)!.AsObject();
        declaration["contentSourceId"] = Guid.NewGuid();
        return RefusesAsync(HttpMethod.Post, "/api/pipelines", declaration.ToJsonString(), fields, operand);
    }

    [Fact]
    public async Task PipelineParts_ShouldNameTheirFields_AfterThePipelineIsFound()
    {
        var source = await fixture.DeclareContentSourceAsync("fields-" + Guid.NewGuid().ToString("N")[..8]);
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var declared = await client.PostAsync("/api/pipelines", Json($$"""{"contentSourceId":"{{source}}"}"""));
        var path = "/api/pipelines/" + (await Shared.ApiResponses.DataAsync(declared)).GetProperty("id").GetString();

        await RefusesAsync(HttpMethod.Put, path, """{"scope":{"url":"/x"},"schedules":[null],"limits":{"maxPages":101}}""",
            "scope.url pipelines.scope_url_malformed|schedules[0] NotNullValidator|limits.maxPages pipelines.max_pages_out_of_range", "To=100", at: 2);
        // The body of a stage is the row itself, so its paths start there.
        await RefusesAsync(HttpMethod.Put, path + "/stages",
            """{"type":"postFollowUpCapture","modeType":"interval","every":"PT14S","stage":{"batchSize":0,"gapMs":60001}}""",
            "every schedules.follow_up_interval_too_short|stage.batchSize schedules.follow_up_batch_out_of_range|stage.gapMs schedules.gap_out_of_range", "MinSeconds=15");
        await RefusesAsync(HttpMethod.Get, path + "/discoveries?status=lost&limit=201", null,
            "status discoveries.status_unknown|limit request.limit_out_of_range", "From=1", at: 1);

        using var unknown = await client.PutAsync("/api/pipelines/" + Guid.NewGuid(), Json("""{"scope":{},"schedules":[null]}"""));
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound, "the target is looked for before its input is judged");
    }

    /// <summary>Each pushed or operator body that needs no stored target to be judged.</summary>
    public static TheoryData<string, string, string, string> Posts => new()
    {
        { "/api/posts/captures", Capture("""{"externalKey":"","url":"ftp://a.example"}""", $$$"""{"language":{"code":"{{{new string('l', 1000)}}}"}}"""),
            "capture.externalKey NotEmptyValidator|capture.url posts.url_not_web|envelope.language.code MaximumLengthValidator", "" },
        { "/api/posts/captures", Capture("""{"capturedAtUtc":"2999-01-01T00:00:00Z"}""", "{}"),
            "capture.capturedAtUtc posts.captured_at_ahead", "Minutes=5" },
        { "/api/posts/captures", Capture("""{"warnings":[null]}""", """{"sourceTags":[null]}"""),
            "capture.warnings[0] NotNullValidator|envelope.sourceTags[0] NotNullValidator", "" },
        { "/api/posts/observations",
            """{"contentSourceId":"5d1c5f0e-4e0a-4d0e-9a55-0d6b6a1c7c11","observation":{"externalKey":"","signalType":"present","reason":"x"}}""",
            "observation.externalKey NotEmptyValidator|observation.reason posts.observation_reason_unsupported", "" },
        { "/api/post-merges",
            """{"survivorId":"5d1c5f0e-4e0a-4d0e-9a55-0d6b6a1c7c11","loserId":"5d1c5f0e-4e0a-4d0e-9a55-0d6b6a1c7c11"}""",
            "loserId post_merges.same_post", "" },
        { "/api/processing/reruns", "{}", "postIds processing.scope_ambiguous", "" },
        { "/api/processing/reruns", """{"shouldIncludeAllContentSources":true,"useCases":["zz"],"promptBefore":0}""",
            "useCases[0] processing.use_cases_unknown|promptBefore processing.prompt_version_not_positive",
            "UseCases=post-tags, extract-event, extract-listing" },
        { "/api/processing/eval-sets", """{"set":"Bad Set","useCase":"zz","sample":501}""",
            "set processing.eval_set_key_malformed|useCase processing.use_case_unknown|sample processing.sample_out_of_range",
            "UseCases=post-tags, extract-event, extract-listing" },
    };

    [Theory]
    [MemberData(nameof(Posts))]
    public Task PostBody_ShouldNameEachField_WhenItIsNotValid(
        string path,
        string body,
        string fields,
        string operand) =>
        RefusesAsync(HttpMethod.Post, path, body, fields, operand, at: fields.StartsWith("set ", StringComparison.Ordinal) ? 1 : 0);

    [Fact]
    public async Task ReadingPace_ShouldNameItsField_AfterTheSourceIsFound()
    {
        var source = await fixture.DeclareContentSourceAsync("pace-" + Guid.NewGuid().ToString("N")[..8]);

        await RefusesAsync(HttpMethod.Put, $"/api/content-sources/{source}/reading", """{"minDelayMs":999}""",
            "minDelayMs content_sources.reading_pace_out_of_range", "From=1000");
    }

    [Fact]
    public async Task RunReads_ShouldNameEachQueryParameter_AsABodyFieldIsNamed()
    {
        var source = await fixture.DeclareContentSourceAsync("runs-" + Guid.NewGuid().ToString("N")[..8]);
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var declared = await client.PostAsync("/api/pipelines", Json($$"""{"contentSourceId":"{{source}}"}"""));
        var pipeline = (await Shared.ApiResponses.DataAsync(declared)).GetProperty("id").GetString();
        using var started = await client.PostAsync("/api/runs", Json($$"""{"pipelineId":"{{pipeline}}"}"""));
        var run = (await Shared.ApiResponses.DataAsync(started)).GetProperty("id").GetString();
        var tooMany = string.Join('&', Enumerable.Range(0, RunListConstants.MaxNamedPipelines + 1).Select(_ => "pipelineId=" + Guid.NewGuid()));
        var runs = $"/api/content-sources/{source}/runs";

        await RefusesAsync(HttpMethod.Get, "/api/runs?limit=0", null, "limit request.limit_out_of_range", "From=1");
        await RefusesAsync(HttpMethod.Get, "/api/runs?" + tooMany, null, "pipelineId runs.too_many_pipelines", $"max={RunListConstants.MaxNamedPipelines}");
        await RefusesAsync(HttpMethod.Get, runs + "?pageToken=x", null, "pageToken PageTokenInvalid", "");
        await RefusesAsync(HttpMethod.Get, runs + "?from=2026-01-02T00:00:00Z&to=2026-01-01T00:00:00Z", null, "from runs.range_invalid", "");
        await RefusesAsync(HttpMethod.Get, $"/api/runs/{run}/audit?offset=-1&limit=201", null,
            "offset runs.attempt_page_invalid|limit runs.attempt_page_invalid", "");
        await RefusesAsync(HttpMethod.Get, $"/api/pipelines/{pipeline}/discoveries?cursor=x", null, "cursor discoveries.cursor_invalid", "");
        await RefusesAsync(HttpMethod.Put, $"/api/pipelines/{pipeline}/stages", """{"type":"capture","modeType":"interval","every":"PT1H"}""",
            "type pipelines.stage_required", "");
        await RefusesAsync(HttpMethod.Put, $"/api/pipelines/{pipeline}/stages", """{"type":"postFollowUpCapture","modeType":"interval","every":"PT1H"}""",
            "stage pipelines.stage_required", "");
    }

    /// <summary>Builds a capture push from the members a case changes.</summary>
    private static string Capture(string capture, string envelope)
    {
        var body = JsonNode.Parse("""
            {"contentSourceId":"5d1c5f0e-4e0a-4d0e-9a55-0d6b6a1c7c11",
             "capture":{"externalKey":"k","url":"https://a.example","requestUrl":"https://a.example","finalUrl":"https://a.example",
                        "capturedAtUtc":"2026-01-01T00:00:00Z","body":"","contentProjection":"a"},
             "envelope":{"extraction":{"normVersion":"test@1","rulesVersion":"test@1"}}}
            """)!.AsObject();
        foreach (var (part, changes) in new[] { ("capture", capture), ("envelope", envelope) })
            foreach (var (name, value) in JsonNode.Parse(changes)!.AsObject())
                body[part]![name] = value?.DeepClone();

        return body.ToJsonString();
    }

    private static string Rows(params string[] rows) => "{\"schedules\":[" + string.Join(',', rows) + "]}";

    /// <summary>Requests the host cannot read answer the same shape as those a validator refuses.</summary>
    [Theory]
    [InlineData("POST", "/api/tenants", """{"slug":"a"}""", "")]
    [InlineData("POST", "/api/tenants", """{"slug":null,"name":"A"}""", "slug")]
    [InlineData("POST", "/api/tenants", """{"slug":["a"],"name":"A"}""", "slug")]
    [InlineData("POST", "/api/tenants", "[]", "")]
    [InlineData("POST", "/api/tenants", "null", "")]
    [InlineData("POST", "/api/tenants", "", "")]
    [InlineData("POST", "/api/pipelines", """{"contentSourceId":"5d1c5f0e-4e0a-4d0e-9a55-0d6b6a1c7c11","limits":{"maxPages":"x"}}""", "limits.maxPages")]
    [InlineData("PUT", "/api/pipelines/5d1c5f0e-4e0a-4d0e-9a55-0d6b6a1c7c11", """{"scope":{},"schedules":{}}""", "schedules")]
    [InlineData("POST", "/api/runs", """{"pipelineId":"5d1c5f0e-4e0a-4d0e-9a55-0d6b6a1c7c11","type":99}""", "type")]
    public async Task UnreadableBody_ShouldAnswerTheSameShape(
        string method,
        string path,
        string? body,
        string property)
    {
        foreach (var language in Languages)
        {
            var errors = (await ProblemAsync(new HttpMethod(method), path, body, language)).GetProperty("errors").EnumerateArray().ToList();

            errors.Should().OnlyContain(error => error.GetProperty("code").GetString()!.StartsWith("request.value_", StringComparison.Ordinal)
                && !string.IsNullOrWhiteSpace(error.GetProperty("message").GetString()));
            errors[0].GetProperty("property").GetString().Should().Be(property);
        }
    }

    /// <summary>A member the contract does not know is left out, as before; it hides no error of the known ones.</summary>
    [Fact]
    public Task UnknownMember_ShouldBeIgnored() =>
        RefusesAsync(HttpMethod.Post, "/api/tenants", """{"slug":"a","name":"","colour":"red"}""", "name NotEmptyValidator", "");

    /// <summary>The query strings a post search is refused for, a new search and a saved page.</summary>
    public static TheoryData<string, string, string> PostSearches => new()
    {
        { "searchText=a&pageSize=501&pageToken=-1", "pageSize InclusiveBetweenValidator|pageToken GreaterThanOrEqualValidator", "To=500" },
        { "searchText=a&pageToken=1", "pageToken search.page_token_not_first", "ComparisonValue=0" },
        { "searchText=%EF%BF%BE", "searchText search.text_unreadable", "" },
        { "searchText=a&tag=%00", "tag StorableTextValidator", "" },
        { "searchText=a&shouldIncludeAnswer=true", "shouldIncludeAnswer search.answers_need_ai_mode", "" },
        { "searchText=a&dateFilter.start=2026-10-18&dateFilter.end=2026-10-17",
            "dateFilter.type search.date_type_unknown|dateFilter.end search.date_range_reversed", "" },
        { "searchText=a&includeContentSourceIds=00000000-0000-0000-0000-000000000000", "includeContentSourceIds search.filter_ids_invalid", "" },
        { "searchId=00000000-0000-0000-0000-000000000000", "searchId NotEmptyValidator", "" },
        { "searchId=5d1c5f0e-4e0a-4d0e-9a55-0d6b6a1c7c11", "searchId search.saved_search_unavailable", "" },
        { "searchId=5d1c5f0e-4e0a-4d0e-9a55-0d6b6a1c7c11&searchText=a", "searchId search.saved_page_takes_no_filters", "" },
    };

    [Theory]
    [MemberData(nameof(PostSearches))]
    public Task PostSearch_ShouldNameEachQueryParameter_WhenItIsNotValid(
        string query,
        string fields,
        string operand) =>
        RefusesAsync(HttpMethod.Get, "/api/_test/post-search?" + query, null, fields, operand);

    /// <summary>The subject reads a filter is refused for, with its query string.</summary>
    public static TheoryData<string, string, string> SubjectReads => new()
    {
        { $"?q={new string('q', 301)}&year=1&type=x&domain=x%20y&limit=0",
            "q subjects.query_length|year subjects.year_out_of_range|type subjects.type_unknown|domain subjects.domain_malformed|limit request.limit_out_of_range",
            "MaxLength=300" },
        { "?q=a%00", "q StorableTextValidator", "" },
        { "?cursor=AAAA", "cursor subjects.cursor_invalid", "" },
        { "?q=a&cursor=AAAA", "cursor subjects.cursor_with_query", "" },
        { "/5d1c5f0e-4e0a-4d0e-9a55-0d6b6a1c7c11/posts?year=1&role=x&limit=201",
            "year subjects.year_out_of_range|role subjects.role_unknown|limit request.limit_out_of_range", "" },
        { "/calendar", "from subjects.calendar_days_missing|to subjects.calendar_days_missing", "" },
        { "/calendar?from=2026-01-01&to=2027-01-03", "to subjects.calendar_too_long", "MaxDays=366" },
        { "/events?limit=501", "limit request.limit_out_of_range", "To=500" },
        { "/events?cursor=AAAA", "cursor subjects.cursor_invalid", "" },
    };

    [Theory]
    [MemberData(nameof(SubjectReads))]
    public Task SubjectRead_ShouldNameEachQueryParameter_WhenItIsNotValid(
        string read,
        string fields,
        string operand) =>
        RefusesAsync(HttpMethod.Get, "/api/subjects" + read, null, fields, operand);

    [Fact]
    public async Task ContentSourcePosts_ShouldNameEachField_AfterTheSourceIsFound()
    {
        var source = $"/api/content-sources/{await fixture.DeclareContentSourceAsync("fields-" + Guid.NewGuid().ToString("N")[..8])}";
        var broken = $$$"""{"limit":91,"search":"{{{new string('s', 201)}}}","filters":{"type":["{{{new string('v', 201)}}}"]}}""";

        await RefusesAsync(HttpMethod.Get, source + "/posts?limit=501", null, "limit request.limit_out_of_range", "To=500");
        foreach (var query in (string[])[source + "/posts/query", source + "/processed/query"])
        {
            await RefusesAsync(HttpMethod.Post, query, broken,
                "search MaximumLengthValidator|filters[type][0] MaximumLengthValidator|limit InclusiveBetweenValidator", "To=90", at: 2);
            await RefusesAsync(HttpMethod.Post, query, """{"cursor":"x"}""", "cursor content_sources.cursor_invalid", "");
            // A readable cursor of another query is refused against this one.
            await RefusesAsync(HttpMethod.Post, query, """{"cursor":"eyJhIjoxfQ=="}""", "cursor content_sources.cursor_mismatch", "");
        }
    }

    private static readonly string?[] Languages = [null, "ru", "uz"];

    private async Task RefusesAsync(
        HttpMethod method,
        string path,
        string? body,
        string fields,
        string operand,
        int at = 0)
    {
        var expected = fields.Split('|').Select(field => (Property: field[..field.LastIndexOf(' ')], Code: field[(field.LastIndexOf(' ') + 1)..])).ToList();

        foreach (var language in Languages)
        {
            var problem = await ProblemAsync(method, path, body, language);

            problem.GetProperty("code").GetString().Should().Be(nameof(AppErrorType.Validation));
            var errors = problem.GetProperty("errors").EnumerateArray().ToList();
            errors.Select(error => (error.GetProperty("property").GetString()!, error.GetProperty("code").GetString()!)).Should().Equal(expected, body);
            var messages = errors.Select(error => error.GetProperty("message").GetString()!).ToList();
            problem.GetProperty("detail").GetString().Should().Be(string.Join(' ', messages.Distinct()));
            foreach (var (message, (_, code)) in messages.Zip(expected))
            {
                message.Replace(StepConstants.KeyPattern, string.Empty).Should().NotContain("{").And.NotBeNullOrWhiteSpace();
                // The first word is the same whatever the operands are, and it differs in each language.
                if (language is not null)
                    message.Should().StartWith(TextOf(code, language).Split(['{', ' ', '«'])[0]).And.NotBe(TextOf(code, null));
            }
            if (operand.Length > 0)
                errors[at].GetProperty("params").GetProperty(operand.Split('=')[0]).ToString().Should().Be(operand.Split('=')[1]);
        }
    }

    private static string TextOf(string code, string? language)
    {
        var declared = new[] { typeof(ScfdErrorText).Assembly, typeof(ScfdModuleAssembly).Assembly }
            .SelectMany(assembly => assembly.DeclaredErrorTexts()).SingleOrDefault(text => text.Key == code);
        return language is null ? declared?.Text ?? code
            : declared?.Translations[language] ?? (language == "ru" ? ValidatorTextConstants.Russian : ValidatorTextConstants.Uzbek)[code];
    }

    private async Task<string> TenantAsync()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var response = await client.PostAsync("/api/tenants", Json($$"""{"slug":"fields-{{Guid.NewGuid().ToString("N")[..8]}}","name":"Fields"}"""));
        return (await Shared.ApiResponses.DataAsync(response)).GetProperty("id").GetString()!;
    }

    private async Task<JsonElement> ProblemAsync(
        HttpMethod method,
        string path,
        string? body,
        string? language)
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : Json(body) };
        if (language is not null)
            request.Headers.Add("Accept-Language", language);
        using var response = await client.SendAsync(request);

        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, text);
        (response.Content.Headers.ContentType?.MediaType).Should().Be("application/problem+json");
        return JsonNode.Parse(text)!.Deserialize<JsonElement>();
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");
}
