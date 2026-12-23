using System.Text.Json;
using AwesomeAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Scfd.Api.Configurations;
using Scfd.Infrastructure.Subjects.Services;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Module.Subjects;

namespace ScfdSources.Tests.E2E;

/// <summary>The event match advisor over the shared AI runner and its inference log, with a scripted model.</summary>
public sealed class EventMatchAdvisorTests
{
    private const string Schema = """
        {"type":"object","properties":{"decision":{"type":"string","enum":["link","create","review"]},"subjectId":{"type":["string","null"]}},"required":["decision","subjectId"],"additionalProperties":false}
        """;
    private static readonly AiModelRef Model = new("anthropic", "claude-haiku-5-5");

    [Fact]
    public async Task Advise_ShouldLogAndPriceItsOnlyCall()
    {
        var caller = new ScriptedAiModelCaller();
        await using var database = await ContentSourcePostgres.NewDatabaseAsync();
        await using var host = Build(database, caller);
        await host.ConfigureAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var prompts = scope.ServiceProvider.GetRequiredService<IPromptsBroker>();
        (await prompts.PutUseCaseAsync(new UseCaseModel
        {
            Key = HaikuEventMatchAdvisor.UseCase, PromptMode = PromptMode.Versioned, KeepOutputs = true, OutputSchema = Schema,
        })).ValueOrThrow();
        (await prompts.SavePromptAsync(new PromptDraft
        {
            UseCase = HaikuEventMatchAdvisor.UseCase, SystemTemplate = "Match.\n{{eventFormats}}", UserTemplate = "{{evidence}}", By = "operator",
        })).ValueOrThrow();
        var candidate = Candidate();
        caller.Enqueue(ScriptedAiModelCaller.Answer(JsonSerializer.Serialize(new { decision = "link", subjectId = candidate.SubjectId }),
            inputTokens: 10_000, outputTokens: 2_000));
        var advisor = scope.ServiceProvider.GetRequiredService<IEventMatchAdvisor>();

        var decision = await advisor.AdviseAsync(Evidence(), (_, _) => Task.FromResult<IReadOnlyList<EventMatchCandidate>>([candidate]),
            CancellationToken.None);

        decision.Should().Be(new EventMatchDecision("link", candidate.SubjectId));
        JsonSerializer.Serialize(caller.Requests.Should().ContainSingle().Which).Should().Contain(candidate.SubjectId.ToString());
        (await ScalarAsync(database, """
            SELECT count(*) || ':' || min(use_case) || ':' || (min(cost_micro_usd)>0) || ':' || min(input_tokens) FROM ai.ai_inferences
            """)).Should().Be("1:resolve-event-match:true:10000");

        var none = await advisor.AdviseAsync(Evidence(), (_, _) => Task.FromResult<IReadOnlyList<EventMatchCandidate>>([]), CancellationToken.None);

        none.Should().BeNull();
        caller.Requests.Should().ContainSingle("without a candidate there is nothing to ask");
    }

    private static EventMatchEvidence Evidence() => new("Poetry evening", null, null, "Teplo Store", "Tashkent", null, null, null, "report",
        "2026-11-13", null, "Recap of the evening.");

    private static EventMatchCandidate Candidate() => new(Guid.Parse("5b0c4a52-6d1f-4c0e-9a53-0c1f5c1f7a11"), "Poetry Night", [], null, "Teplo Store",
        "Tashkent", null, "2026-11-13", null, "An evening of poetry.");

    private static WebApplication Build(string database, IAiModelCaller caller)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Program).Assembly.GetName().Name,
            EnvironmentName = "Development",
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DB_CONNECTION"] = database,
            ["Scfd:Operator:ApiKey"] = "hv_" + new string('r', 32),
            ["Scfd:Worker:Enabled"] = "false",
            ["Scfd:Processing:Ai:Enabled"] = "true",
            ["Scfd:Subjects:MatchModel"] = Model.ToString(),
            ["Ai:Module:RetriesPerModel"] = "0",
            ["AllowedHosts"] = "localhost",
            ["Logging:LogLevel:Default"] = "Warning",
        });
        builder.WebHost.UseTestServer();
        builder.Configure();
        builder.Services.AddFakeFiles();
        builder.Services.AddSingleton(caller);
        return builder.Build();
    }

    private static async Task<string?> ScalarAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(database);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        return (await command.ExecuteScalarAsync())?.ToString();
    }
}
