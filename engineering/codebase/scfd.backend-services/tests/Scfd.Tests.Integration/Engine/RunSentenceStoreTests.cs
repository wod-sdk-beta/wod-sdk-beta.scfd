using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Checks that the engine keeps each sentence of a run with what says it in another language.</summary>
public sealed class RunSentenceStoreTests
{
    private const string Columns = "message,message_key,message_args";
    private const string Outside = "Provider said no.";

    private static readonly LocalizableText Declared = RunStepTexts.Pair.ToText(
        [("first", RunStepTexts.ClaimedOut.ToText([("count", 21)])), ("second", new LocalizableText(Outside))]);

    [Fact]
    public async Task Result_ShouldKeepTheKeyAndTheArguments_InTheRunTheAttemptAndTheOperation()
    {
        await using var host = await StartAsync(Declared);

        var (run, attempts) = await RunAsync(host);

        run.Message.Should().Be(Declared);
        var first = run.Message!.Arguments["first"].Should().BeOfType<LocalizableText>().Subject;
        first.Key.Should().Be(RunStepTexts.ClaimedOut.Key);
        first.Arguments["count"].Should().Be(21L);
        run.Message.Arguments["second"].Should().Be(Outside);
        var attempt = attempts.Should().ContainSingle().Subject;
        attempt.Message.Should().Be(Declared);
        attempt.Operations.Single(operation => operation.Key == "ask").Result!.Message.Should().Be(Declared);
        const string arguments = """{"first": {"key": "steps.claimed_out", "args": {"count": 21}}, "second": "Provider said no."}""";
        foreach (var table in new[] { "runs", "step_attempts" })
            (await host.ScalarAsync<string>($"SELECT concat_ws('|',{Columns}) FROM scfd.{table}")).Should().Be($"{Declared.Text}|{RunStepTexts.Pair.Key}|{arguments}");
    }

    [Fact]
    public async Task Result_ShouldLeaveNoKeyOfTheSentenceBefore_WhenTheNextOneComesFromOutside()
    {
        await using var host = await StartAsync(Declared, Outside);

        var (run, attempts) = await RunAsync(host);

        run.Message.Should().Be(new LocalizableText(Outside));
        // Both attempts may start on the same tick, so the page names each one, never the order they are read in.
        attempts.Single(attempt => !attempt.Target.EndsWith("page=1", StringComparison.Ordinal)).Message.Should().Be(Declared);
        attempts.Single(attempt => attempt.Target.EndsWith("page=1", StringComparison.Ordinal)).Message.Should().Be(new LocalizableText(Outside));
        (await host.ScalarAsync<bool>("SELECT message_key IS NULL AND message_args IS NULL FROM scfd.runs")).Should().BeTrue();
    }

    /// <summary>Starts a host whose listing step answers one page per sentence.</summary>
    private static Task<EngineHost> StartAsync(params LocalizableText[] sentences) =>
        EngineHost.StartAsync(services => services.ReplaceStepBrokers(_ => new Speaker(sentences)));

    private static async Task<(RunModel Run, List<RunAttemptModel> Attempts)> RunAsync(EngineHost host)
    {
        var pipeline = (await host.RegisterAsync()).PipelineId;
        using var scope = host.Services.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var queued = EngineHost.Data(await runs.StartAsync(pipeline, WorkType.Capture));
        await host.DrainAsync();
        await using var connection = new NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync();

        return (EngineHost.Data(await runs.GetAsync(queued.Id)),
            await PostgresWorkItemRepository.ReadAttemptsAsync(connection, queued.Id, 0, 10, isNewestFirst: false, CancellationToken.None));
    }

    private sealed class Speaker(LocalizableText[] sentences) : IStepBroker
    {
        public string AdapterKey => "generic-site";

        public string StepKey => "enumerate";

        public async Task<StepResult> ExecuteAsync(
            StepItem item,
            IStepContext context,
            CancellationToken cancellationToken = default)
        {
            int page = item.Payload is { } payload ? payload.GetProperty("page").GetInt32() : 0;
            await context.RunOperationAsync("ask", () => Task.FromResult(page), _ => new(StepOperationStatus.Failed, Message: sentences[page]));

            return new StepResult
            {
                OutcomeType = FetchOutcomeType.Ok, Message = sentences[page],
                Next = page + 1 == sentences.Length ? []
                    : [new() { StepKey = StepKey, Target = $"https://mstar.uz/events?page={page + 1}", Payload = JsonSerializer.SerializeToElement(new { page = page + 1 }) }],
            };
        }
    }
}
