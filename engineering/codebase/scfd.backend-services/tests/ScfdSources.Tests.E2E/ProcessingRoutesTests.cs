using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Scfd.Api.Configurations;
using Scfd.Api.Processing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using static Scfd.Tests.Shared.ApiResponses;

namespace ScfdSources.Tests.E2E;

/// <summary>The AI operator controls on the source host: <c>api/processing</c>, its verbs and <c>api/ai</c>.</summary>
public sealed class ProcessingRoutesTests
{
    private const string OperatorKey = "hv_ProcessingRoutesOperator00000000";
    private const string AiEnabledSetting = "Scfd:Processing:Ai:Enabled";

    [Fact]
    public async Task ProcessingRoutes_ShouldServeTheOperatorOnlyAndMirrorTheVerbs()
    {
        await using var host = await StartAsync(ai: true);
        using var client = Client(host, OperatorKey);
        var postId = await SeedAsync(host.Services);
        using var reader = Client(host, await TenantKeyAsync(client));

        (await reader.PostAsJsonAsync("/api/processing/reruns", new { shouldIncludeAllContentSources = true, isDryRun = true })).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await reader.GetAsync($"/api/processing/reruns/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await reader.PostAsJsonAsync("/api/processing/eval-sets", new { set = "x", useCase = "post-tags" })).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await reader.GetAsync("/api/ai/usecases")).StatusCode.Should().Be(HttpStatusCode.Forbidden, "a tenant holds no ai.* scope");
        using (var anonymous = host.GetTestClient())
            (await anonymous.GetAsync("/api/ai/usecases")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var dry = await client.PostAsJsonAsync("/api/processing/reruns", new { shouldIncludeAllContentSources = true, useCases = new[] { "post-tags" }, isDryRun = true });

        dry.StatusCode.Should().Be(HttpStatusCode.OK);

        var counts = await DataAsync(dry);

        counts.GetProperty("queued").GetInt64().Should().Be(1);
        (!counts.TryGetProperty("runId", out var noRun) || noRun.ValueKind == JsonValueKind.Null).Should().BeTrue("a dry run queues no run");

        var queued = await client.PostAsJsonAsync("/api/processing/reruns", new { postIds = new[] { postId }, useCases = new[] { "post-tags" } });

        queued.StatusCode.Should().Be(HttpStatusCode.Accepted);

        string runId = (await DataAsync(queued)).GetProperty("runId").GetString()!;

        queued.Headers.Location!.ToString().Should().Be($"/api/processing/reruns/{runId}");

        var status = await DataAsync(await client.GetAsync($"/api/processing/reruns/{runId}"));

        status.GetProperty("remaining").GetProperty("post-tags").GetProperty("waiting").GetInt64().Should().Be(1);
        status.GetProperty("isDone").GetBoolean().Should().BeFalse();
        (await client.GetAsync($"/api/processing/reruns/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.PostAsJsonAsync("/api/processing/reruns", new { shouldIncludeAllContentSources = true, postIds = new[] { postId } })).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);

        var verbStatus = await VerbAsync(host.Services, "status", "--run", runId);

        verbStatus.Exit.Should().Be(0, verbStatus.Error);
        using (var line = JsonDocument.Parse(verbStatus.Output))
            line.RootElement.GetProperty("runId").GetString().Should().Be(runId);
        var verbDry = await VerbAsync(host.Services, "rerun", "--all-sources", "--use-case", "post-tags", "--dry-run");

        verbDry.Exit.Should().Be(0, verbDry.Error);
        verbDry.Output.TrimEnd().Split('\n').Should().ContainSingle();
        using (var line = JsonDocument.Parse(verbDry.Output))
            line.RootElement.GetProperty("isDryRun").GetBoolean().Should().BeTrue();
        (await VerbAsync(host.Services, "rerun", "--all-sources", "--dry-run", "--by", new string('b', 101))).Exit
            .Should().Be(0, "a note on who asked never stops the operator's re-run");
        (await VerbAsync(host.Services, "rerun")).Exit.Should().Be(1, "a re-run names exactly one scope");
        (await VerbAsync(host.Services, "rerun", "--posts", "not-a-guid")).Exit.Should().Be(2);
        (await VerbAsync(host.Services, "status", "--run", Guid.NewGuid().ToString())).Exit.Should().Be(1);

        var set = await client.PostAsJsonAsync("/api/processing/eval-sets", new { set = "e2e-tags", useCase = "post-tags", sample = 5, seed = 3 });

        set.StatusCode.Should().Be(HttpStatusCode.OK);
        (await DataAsync(set)).GetProperty("added").GetInt32().Should().Be(1);

        var items = await DataAsync(await client.GetAsync("/api/ai/evals/sets/e2e-tags/items"));

        items.GetArrayLength().Should().Be(1, "the AI API serves the set to the operator");
        items[0].GetProperty("tags").EnumerateArray().Select(tag => tag.GetString()).Should().Contain("unreviewed");

        var verbSet = await VerbAsync(host.Services, "eval-set", "--set", "e2e-tags", "--use-case", "post-tags", "--sample", "5", "--seed", "3");

        verbSet.Exit.Should().Be(0, verbSet.Error);
        using (var line = JsonDocument.Parse(verbSet.Output))
            line.RootElement.GetProperty("skipped").GetInt32().Should().Be(1, "the post is in the set already");
        verbSet.Output.Should().NotContain("Moda");
    }

    [Fact]
    public async Task AiRoutes_ShouldReturn404AndReruns409_WhenSharedAiIsOff()
    {
        await using var host = await StartAsync(ai: false);
        using var client = Client(host, OperatorKey);

        (await client.GetAsync("/api/ai/usecases")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await client.PostAsJsonAsync("/api/processing/reruns", new { shouldIncludeAllContentSources = true, isDryRun = true })).StatusCode
            .Should().Be(HttpStatusCode.Conflict);
        (await client.PostAsJsonAsync("/api/processing/eval-sets", new { set = "x", useCase = "post-tags" })).StatusCode
            .Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ProcessingStatus_ShouldCountTheParkedPosts_WhenNoRerunIsQueued()
    {
        await using var host = await StartAsync(ai: true);
        using var client = Client(host, OperatorKey);
        using var reader = Client(host, await TenantKeyAsync(client));
        var postId = await SeedAsync(host.Services);
        await ParkAsync(host.Configuration["DB_CONNECTION"]!, postId);

        (await reader.GetAsync("/api/processing/status")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var parked = (await DataAsync(await client.GetAsync("/api/processing/status"))).GetProperty("parked");
        var verb = await VerbAsync(host.Services, "status");

        verb.Exit.Should().Be(0, verb.Error);
        using var line = JsonDocument.Parse(verb.Output);
        foreach (var counts in new[] { parked, line.RootElement.GetProperty("parked") })
            (counts.GetProperty("post-tags").GetInt64(), counts.GetProperty("extract-event").GetInt64(), counts.GetProperty("extract-listing").GetInt64())
                .Should().Be((1, 0, 0));
    }

    /// <summary>Leaves a post's tags row as twelve charged failures do: never due again, in no re-run.</summary>
    private static async Task ParkAsync(string database, Guid postId)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var park = new NpgsqlCommand($"""
            INSERT INTO scfd.post_work(post_id,kind,content_hash,queued_at,not_before,attempts,last_error)
            SELECT id,'post-tags',{PostTagsContent.SqlHash("base")},now(),'infinity',12,'badRequest' FROM scfd.posts WHERE id=@post
            ON CONFLICT (post_id,kind) DO UPDATE SET not_before='infinity',attempts=12,last_error='badRequest',run_id=NULL
            """, connection);
        park.Parameters.AddWithValue("post", postId);
        (await park.ExecuteNonQueryAsync()).Should().Be(1);
    }

    private static async Task<WebApplication> StartAsync(bool ai)
    {
        var database = await ContentSourcePostgres.NewDatabaseAsync();
        var builder = TestHostBuilder.Compose(new()
        {
            ["DB_CONNECTION"] = database,
            ["Scfd:Operator:ApiKey"] = OperatorKey,
            [AiEnabledSetting] = ai ? "true" : "false",
            ["Ai:Module:RetriesPerModel"] = "0",
            [$"{PostTagsConstants.SectionName}:Enabled"] = "true",
        });
        builder.Services.AddSingleton<IAiModelCaller>(new ScriptedAiModelCaller());
        var host = builder.BuildOwning(database);
        await host.ConfigureAsync();
        await host.StartAsync();
        if (ai)
        {
            await using var scope = host.Services.CreateAsyncScope();
            var prompts = scope.ServiceProvider.GetRequiredService<IPromptsBroker>();
            (await prompts.PutUseCaseAsync(new UseCaseModel
            {
                Key = PostTagsConstants.UseCase, PromptMode = PromptMode.Versioned, OutputSchema = PostTagsDefinition.OutputSchema,
                KeepOutputs = true,
            })).ValueOrThrow();
            (await prompts.SavePromptAsync(new PromptDraft
            {
                UseCase = PostTagsConstants.UseCase, SystemTemplate = "Tag.\n{{taxonomy}}", UserTemplate = "{{title}}\n{{text}}", By = "test",
            })).ValueOrThrow();
        }

        return host;
    }

    private static HttpClient Client(WebApplication host, string key)
    {
        var client = host.GetTestClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", key);
        return client;
    }

    private static async Task<string> TenantKeyAsync(HttpClient client)
    {
        string tenant = (await DataAsync(await client.PostAsJsonAsync("/api/tenants", new { name = "Reader", slug = "reader" })))
            .GetProperty("id").GetString()!;

        return (await DataAsync(await client.PostAsJsonAsync($"/api/tenants/{tenant}/api-keys",
            new { name = "Reader", scopes = new[] { "posts:read", "pipelines:run" } }))).GetProperty("secret").GetString()!;
    }

    private static async Task<Guid> SeedAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var declaration = new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("fashion.example", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("fashion.example") },
            ModelProcessingModeType = ModelProcessingModeType.Manual,
        };
        var source = (await registry.Declarer().DeclareContentSourceAsync(declaration)).ValueOrThrow();
        const string text = "Moda haftaligi dekabrda bo'ladi.";
        var capture = new Capture
        {
            ExternalKey = "fw", Url = "https://fashion.example/fw", RequestUrl = "https://fashion.example/fw", FinalUrl = "https://fashion.example/fw",
            CapturedAtUtc = DateTimeOffset.UtcNow, Body = Encoding.UTF8.GetBytes(text), ContentProjection = text, HttpStatus = 200,
            ContentType = "text/html",
        };
        var envelope = new PostEnvelope
        {
            Type = PostType.Event, Title = "Toshkent moda haftaligi", Text = text, Language = new PostLanguage { Code = "uz" },
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };
        var saved = (await scope.ServiceProvider.GetRequiredService<IPostBroker>()
            .SaveCaptureAsync(source.Id, null, capture, envelope)).ValueOrThrow();
        (await ContentSourceRunControls.SetAsync(services, source.Id, mode: ModelProcessingModeType.Auto)).ValueOrThrow();

        return saved.Post.Id;
    }

    private static Task<(int Exit, string Output, string Error)> VerbAsync(IServiceProvider services, params string[] args) =>
        VerbOutput.CaptureAsync((output, error) => ProcessingVerb.RunAsync(services, args, output, error, CancellationToken.None));
}
