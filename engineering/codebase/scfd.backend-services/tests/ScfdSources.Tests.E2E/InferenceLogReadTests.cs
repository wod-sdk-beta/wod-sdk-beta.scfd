using WoW.Two.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using ScfdAdapters.Tests.Shared;
using Scfd.Api.Configurations;
using Scfd.Api.Tagging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Ai.Evals;
using WoW.Two.Sdk.Beta.Be.Ai.Inferences;
using WoW.Two.Sdk.Beta.Be.Ai.Module;
using WoW.Two.Sdk.Beta.Be.Ai.Prices;
using WoW.Two.Sdk.Beta.Be.Ai.Prompts;
using WoW.Two.Sdk.Beta.Be.Ai.Providers;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using WoW.Two.Sdk.Beta.Be.Ai.Testing.Providers;
using WoW.Two.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.PostSources.Enums;
using WoW.Two.Sdk.Beta.Be.Scfd.Sources.Readers;

namespace ScfdSources.Tests.E2E;

/// <summary>The inference log's read side on the source host with shared AI off: the host composes the log and nothing
/// that calls a model, and the processed read prices each model pass from the log's row, as on a lane that keeps the
/// answers of an earlier run. The answers come from one run with shared AI on and a scripted model; no live call.</summary>
public sealed class InferenceLogReadTests
{
    private const string UnreachableDatabase = "Host=127.0.0.1;Port=1;Database=synthetic;Username=synthetic;Timeout=1";
    private const string AiEnabledSetting = "Scfd:Processing:Ai:Enabled";
    private const string PostText = "Moda haftaligi dekabrda bo'ladi.";
    private const long LatencyMs = 1_234;

    [Theory]
    [InlineData(null, null)]
    [InlineData("internal", "false")]
    public async Task Host_without_shared_ai_composes_the_inference_log_and_nothing_that_calls_a_model(string? audience, string? enabled)
    {
        var builder = Compose(new Dictionary<string, string?>
        {
            ["Scfd:Sources:Audience"] = audience,
            [AiEnabledSetting] = enabled,
            ["Ai:Providers:anthropic:Kind"] = "anthropic",
            ["Ai:Providers:anthropic:ApiKey"] = "fixture-provider-key",
        });

        builder.Services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService))
            .Select(descriptor => descriptor.ImplementationType?.Name)
            .Where(name => name is "PostTagsWorker" or "PostExtractionWorker" or "AiEvalWorker")
            .Should().BeEmpty("no model pass or eval runs on this host");

        // A Development build validates every registration, so a runner left without a provider would refuse here.
        await using var host = builder.Build();
        await using var scope = host.Services.CreateAsyncScope();

        scope.ServiceProvider.GetService<IInferencesBroker>().Should().NotBeNull();
        scope.ServiceProvider.GetService<IAiRunner>().Should().BeNull();
        scope.ServiceProvider.GetService<IPromptsBroker>().Should().BeNull();
        scope.ServiceProvider.GetService<IEvalsBroker>().Should().BeNull();
        scope.ServiceProvider.GetService<IModelPricesBroker>().Should().BeNull();
        scope.ServiceProvider.GetService<IAiModelCaller>().Should().BeNull("no provider is configured");
        scope.ServiceProvider.GetService<IAiChatClients>().Should().BeNull();
        scope.ServiceProvider.GetService<IPostTagsBroker>().Should().BeNull();
    }

    [Theory]
    [InlineData("false")]
    [InlineData("true")]
    public async Task Public_host_composes_no_inference_log(string enabled)
    {
        await using var host = Compose(new Dictionary<string, string?>
        {
            ["Scfd:Sources:Audience"] = "public",
            [AiEnabledSetting] = enabled,
        }).Build();
        await using var scope = host.Services.CreateAsyncScope();

        scope.ServiceProvider.GetService<IInferencesBroker>().Should().BeNull();
        scope.ServiceProvider.GetService<IAiRunner>().Should().BeNull();
    }

    [Fact]
    public async Task Processed_read_prices_a_pass_from_its_log_row_with_shared_ai_off()
    {
        string database = await PostSourcePostgres.NewDatabaseAsync();
        var tagged = await TagOnePostWithSharedAiAsync(database);
        var row = await LogRowAsync(database, tagged.InferenceId);

        await using var host = Compose(new Dictionary<string, string?> { ["DB_CONNECTION"] = database }).Build();
        await host.ConfigureAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var overview = scope.ServiceProvider.GetRequiredService<IPostSourceOverviewBroker>();

        var page = (await overview.QueryPostSourceProcessedAsync(tagged.PostSourceId, new PostSourceProcessedQuery())).ValueOrThrow();

        var answer = page.Items.Should().ContainSingle().Which.Tags.Answer;
        answer.Should().Match<ProcessedAnswerModel>(value => value.Provider == "anthropic" && value.CostMicroUsd == row.CostMicroUsd
            && value.LatencyMs == LatencyMs && value.InputTokens == 10_000 && value.OutputTokens == 2_000);
        row.CostMicroUsd.Should().BePositive("the log priced the call");

        var details = (await overview.GetPostSourceProcessedPostAsync(tagged.PostSourceId, tagged.PostId)).ValueOrThrow();

        var pass = details.Passes.Should().ContainSingle().Subject;
        pass.InferenceId.Should().Be(tagged.InferenceId);
        pass.Answer.CostMicroUsd.Should().Be(row.CostMicroUsd);
        pass.Answer.LatencyMs.Should().Be(LatencyMs);
        pass.Attempts.Should().ContainSingle().Which.Should().Match<ProcessedAttemptModel>(attempt => attempt.Id == tagged.InferenceId
            && attempt.AtUtc == row.AtUtc && attempt.CostMicroUsd == row.CostMicroUsd && attempt.LatencyMs == LatencyMs
            && attempt.Outcome == AiOutcome.Succeeded);
    }

    [Fact]
    public async Task Database_without_the_ai_schema_boots_with_shared_ai_off_and_serves_the_pass_unpriced()
    {
        string database = await PostSourcePostgres.NewDatabaseAsync();
        var tagged = await TagOnePostWithSharedAiAsync(database);
        await ExecuteAsync(database, "DROP SCHEMA ai CASCADE");

        await using var host = Compose(new Dictionary<string, string?> { ["DB_CONNECTION"] = database }).Build();
        await host.ConfigureAsync();

        (await ScalarAsync<long>(database, "SELECT count(*) FROM ai.ai_inferences")).Should().Be(0, "the boot applied the log's set");
        await using var scope = host.Services.CreateAsyncScope();
        var overview = scope.ServiceProvider.GetRequiredService<IPostSourceOverviewBroker>();

        var page = (await overview.QueryPostSourceProcessedAsync(tagged.PostSourceId, new PostSourceProcessedQuery())).ValueOrThrow();

        page.Items.Should().ContainSingle().Which.Tags.Answer.Should().Match<ProcessedAnswerModel>(answer => answer.Provider == "anthropic"
            && answer.CostMicroUsd == null && answer.LatencyMs == null && answer.InputTokens == null);

        var pass = (await overview.GetPostSourceProcessedPostAsync(tagged.PostSourceId, tagged.PostId)).ValueOrThrow().Passes.Single();

        pass.InferenceId.Should().Be(tagged.InferenceId);
        pass.Attempts.Should().BeEmpty();
    }

    /// <summary>A lane database the host first migrated under a former name: its <c>ai</c> schema's marker names the old
    /// instance, and a local boot moves the claim to this host's instance, then prices the pass from the log.</summary>
    [Theory]
    [InlineData("HarvestSources.Api")]
    [InlineData("SCFD.Api")]
    public async Task Local_boot_moves_an_ai_claim_held_under_a_former_host_name_and_prices_the_pass(string formerApplication)
    {
        string database = await PostSourcePostgres.NewDatabaseAsync();
        var tagged = await TagOnePostWithSharedAiAsync(database);
        var row = await LogRowAsync(database, tagged.InferenceId);
        await using var host = Compose(new Dictionary<string, string?> { ["DB_CONNECTION"] = database }).Build();
        string instance = AiOwnerInstance(host.Services);
        string former = formerApplication + instance[instance.IndexOf('@')..];
        SharedAiConfiguration.FormerInstancesOf(instance).Should().Contain(former);
        await ExecuteAsync(database, $"UPDATE ai.migration_schema_owner SET instance = '{former}'");

        await host.ConfigureAsync();

        (await ScalarAsync<string>(database, "SELECT instance FROM ai.migration_schema_owner")).Should().Be(instance);
        (await ScalarAsync<string>(database, "SELECT claimed_by FROM ai.migration_schema_owner")).Should().Be("claim");
        await using var scope = host.Services.CreateAsyncScope();
        var page = (await scope.ServiceProvider.GetRequiredService<IPostSourceOverviewBroker>()
            .QueryPostSourceProcessedAsync(tagged.PostSourceId, new PostSourceProcessedQuery())).ValueOrThrow();

        page.Items.Should().ContainSingle().Which.Tags.Answer.CostMicroUsd.Should().Be(row.CostMicroUsd);
    }

    [Fact]
    public async Task Local_boot_still_refuses_an_ai_schema_another_instance_claimed()
    {
        const string Foreign = "Other.Api@local";
        string database = await PostSourcePostgres.NewDatabaseAsync();
        await using (var first = Compose(new Dictionary<string, string?> { ["DB_CONNECTION"] = database }).Build())
            await first.ConfigureAsync();
        await ExecuteAsync(database, $"UPDATE ai.migration_schema_owner SET instance = '{Foreign}'");

        await using var host = Compose(new Dictionary<string, string?> { ["DB_CONNECTION"] = database }).Build();
        var boot = () => host.ConfigureAsync();

        await boot.Should().ThrowAsync<Exception>().WithMessage($"*'{Foreign}'*may not migrate or use the schema*");
        (await ScalarAsync<string>(database, "SELECT instance FROM ai.migration_schema_owner")).Should().Be(Foreign);
    }

    /// <summary>Tags one post on a host with shared AI on and a scripted model, then stops the host, leaving the answer and
    /// its priced, timed log row in the database.</summary>
    private static async Task<(Guid PostSourceId, Guid PostId, Guid InferenceId)> TagOnePostWithSharedAiAsync(string database)
    {
        var caller = new ScriptedAiModelCaller();
        var builder = Compose(new Dictionary<string, string?>
        {
            [AiEnabledSetting] = "true",
            ["DB_CONNECTION"] = database,
            ["Ai:Module:RetriesPerModel"] = "0",
            [$"{PostTagsConstants.SectionName}:Enabled"] = "true",
        });
        builder.Services.AddSingleton<IAiModelCaller>(caller);
        await using var host = builder.Build();
        await host.ConfigureAsync();

        (await TagsVerbAsync(host.Services, ["prompt", "--file", "-", "--by", "operator"], Draft())).Exit.Should().Be(0);
        var (postSourceId, postId) = await SeedPostAsync(host.Services);
        caller.Enqueue(ScriptedAiModelCaller.Answer(JsonSerializer.Serialize(new
        {
            subjectType = "event", domains = new[] { new { node = "style-fashion", primary = true } }, topics = new[] { "fashion-week" },
            about = "a fashion week", timeframeType = "upcoming", items = 1, language = "uz", confidence = 0.9,
            titleEn = "Tashkent Fashion Week", flags = Array.Empty<object>(),
        }), inputTokens: 10_000, outputTokens: 2_000, latencyMs: LatencyMs));

        var run = await TagsVerbAsync(host.Services, ["run", "--post", postId.ToString()]);

        run.Exit.Should().Be(0, run.Error);
        Guid inferenceId = await ScalarAsync<Guid>(database, "SELECT inference_id FROM scfd.post_tags WHERE post_id=@post AND status='done'",
            ("post", postId));
        return (postSourceId, postId, inferenceId);
    }

    private static async Task<(Guid PostSourceId, Guid PostId)> SeedPostAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var source = (await registry.Declarer().DeclarePostSourceAsync(new PostSourceRegistration
        {
            Spec = PostSourceSpecs.FromLegacy(PostSourceFamily.Site, "fashion.example"),
            PostPublisherId = await registry.Declarer().PublisherIdAsync("fashion.example"),
        })).ValueOrThrow();
        var capture = new Capture
        {
            ExternalKey = "fw", Url = "https://fashion.example/fw", RequestUrl = "https://fashion.example/fw", FinalUrl = "https://fashion.example/fw",
            CapturedAtUtc = DateTimeOffset.UtcNow, Body = Encoding.UTF8.GetBytes(PostText), ContentProjection = PostText, HttpStatus = 200,
            ContentType = "text/html",
        };
        var envelope = new PostEnvelope
        {
            Type = PostType.Event, Title = "Toshkent moda haftaligi", Text = PostText, Language = new PostLanguage { Code = "uz" },
            Extraction = new ExtractionStamp { NormVersion = "test@1", RulesVersion = "test@1" },
        };
        var saved = (await scope.ServiceProvider.GetRequiredService<IPostBroker>()
            .SaveCaptureAsync(source.Id, null, capture, envelope)).ValueOrThrow();

        return (source.Id, saved.Post.Id);
    }

    private static MemoryStream Draft() =>
        new(JsonSerializer.SerializeToUtf8Bytes(new PromptDraft
        {
            UseCase = PostTagsConstants.UseCase,
            SystemTemplate = "Tag the post.\n{{taxonomy}}",
            UserTemplate = "{{title}}\n{{sourceCategory}}\n{{dates}}\n{{place}}\n{{postedAt}}\n{{language}}\n{{text}}",
            By = "draft-author",
        }));

    private static async Task<(long CostMicroUsd, DateTimeOffset AtUtc)> LogRowAsync(string database, Guid inferenceId)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT cost_micro_usd, at FROM ai.ai_inferences WHERE id=@id", connection);
        command.Parameters.AddWithValue("id", inferenceId);
        await using var reader = await command.ExecuteReaderAsync();

        (await reader.ReadAsync()).Should().BeTrue("the run logged its call");
        return (reader.GetInt64(0), reader.GetFieldValue<DateTimeOffset>(1));
    }

    private static string AiOwnerInstance(IServiceProvider services) =>
        services.GetRequiredService<IOptionsMonitor<MigrationOptions>>().Get(AiModuleConstants.MigrationSetName).OwnerInstance!;

    private static async Task<T> ScalarAsync<T>(string database, string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);

        return (T)(await command.ExecuteScalarAsync())!;
    }

    private static async Task ExecuteAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Composes the source host as it deploys, over a database that is unreachable unless the settings name one.</summary>
    private static WebApplicationBuilder Compose(Dictionary<string, string?> settings)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            EnvironmentName = "Development",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DB_CONNECTION"] = UnreachableDatabase,
            ["Scfd:Operator:ApiKey"] = "hv_" + new string('i', 32),
            ["Scfd:Worker:Enabled"] = "false",
            ["AllowedHosts"] = "localhost",
            ["Logging:LogLevel:Default"] = "Warning",
        });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.WebHost.UseTestServer();
        builder.Configure();
        return builder;
    }

    private static async Task<(int Exit, string Output, string Error)> TagsVerbAsync(IServiceProvider services, string[] args,
        Stream? input = null)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        int exit = await PostTagsVerb.RunAsync(services, args, input ?? Stream.Null, output, error, CancellationToken.None);

        return (exit, output.ToString(), error.ToString());
    }
}
