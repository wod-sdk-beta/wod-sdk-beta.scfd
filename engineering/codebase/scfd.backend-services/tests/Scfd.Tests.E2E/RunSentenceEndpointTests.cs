using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using static Scfd.Tests.Shared.ApiResponses;

namespace Scfd.Tests.E2E;

/// <summary>A run's stored sentences are answered as written, wherever the run is read.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class RunSentenceEndpointTests(ScfdApiFixture fixture)
{
    private const string Outside = "Provider said no.";

    private static readonly DateTimeOffset Start = new(2026, 11, 20, 9, 0, 0, TimeSpan.Zero);

    private static readonly string Stopped = RunStepTexts.Pair.ToText(
        [("first", RunStepTexts.ClaimedOut.ToText([("count", 3)])), ("second", RunStepTexts.LeaseExpired.ToText())]);

    [Fact]
    public async Task Sentences_ShouldBeAnsweredAsStored_ForRunsAttemptsOperationsRefusalsAndReadiness()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var seed = await SeedAsync(client, Stopped, Attempts());

        (await BodyAsync(client, $"/api/runs/{seed.Run}")).Should().Be("{\"data\":" + Run(seed) + "}");
        (await BodyAsync(client, $"/api/runs?pipelineId={seed.Pipeline}")).Should().Be("{\"data\":[" + Run(seed) + "]}");
        (await BodyAsync(client, $"/api/runs/{seed.Run}/audit")).Should().Be("{\"data\":[" + Attempts(seed) + "]}");
        Refusal(await ReadAsync(client, "/api/content-sources/overview"), seed).GetRawText().Should().Be(
            """{"at":"2026-11-20T09:05:00+00:00","outcomeType":"blocked","message":"The item was claimed 3 times without finishing; it is not claimed again. Worker lease expired."}""");
        var stages = await ReadAsync(client, $"/api/pipelines/{seed.Pipeline}/stages");
        stages[0].GetProperty("runs").GetRawText().Should().Be($"[{Run(seed)}]");
        Processing(stages).GetProperty("readinessError").GetRawText().Should().Be("\"The capture processor is unavailable.\"");
    }

    /// <summary>One attempt with every kind of operation, and one without any.</summary>
    private static Attempt[] Attempts()
    {
        return
        [
            new(Start, Start.AddSeconds(5), RunStepTexts.LeaseExpired.ToText(),
            [
                new("read", Start, Start.AddSeconds(1), new(StepOperationStatus.Failed, 1, 0, RunStepTexts.JsonInvalidAt.ToText([("line", 7), ("offset", 42)]))),
                new("fetch", Start.AddSeconds(1), Start.AddSeconds(2), new(StepOperationStatus.Failed, Message: Outside, HttpStatus: 502)),
                new("save", Start.AddSeconds(2)),
            ]),
            new(Start.AddMinutes(1), Start.AddMinutes(2), "Worker lease expired.", []),
        ];
    }

    private static JsonElement Refusal(JsonElement overview, Seeded seed)
    {
        return overview.EnumerateArray()
            .Single(source => source.GetProperty("contentSourceId").GetString() == seed.ContentSource).GetProperty("health").GetProperty("lastRefusal");
    }

    private static JsonElement Processing(JsonElement stages)
    {
        return stages.EnumerateArray().Single(stage => stage.GetProperty("type").GetString() == "postContentProcessing");
    }

    /// <summary>The seeded run as the API answers it.</summary>
    private static string Run(Seeded seed)
    {
        return
            $$$"""
            {"id":"{{{seed.Run}}}","pipelineId":"{{{seed.Pipeline}}}","type":"postPreviewCapture","triggerType":"schedule","status":"failed",
            "queuedAtUtc":"2026-11-20T09:00:00+00:00","startedAtUtc":"2026-11-20T09:00:00+00:00","finishedAtUtc":"2026-11-20T09:05:00+00:00",
            "discovered":0,"captured":0,"unchanged":0,"failed":1,"pages":2,"requests":3,"bytes":4,"fetchOutcomeType":"blocked","completionReasonType":"sourceOutcome",
            "message":"The item was claimed 3 times without finishing; it is not claimed again. Worker lease expired.","isAttentionNeeded":true}
            """.ReplaceLineEndings(string.Empty);
    }

    /// <summary>The seeded attempts and their operations as the API answers them.</summary>
    private static string Attempts(Seeded seed)
    {
        return
            $$$"""
            {"workItemId":"{{{seed.Item}}}","step":"detail","target":"https://sentences.example/ad-1","attempt":1,
            "startedAtUtc":"2026-11-20T09:00:00+00:00","finishedAtUtc":"2026-11-20T09:00:05+00:00","outcomeType":"interrupted","message":"Worker lease expired.",
            "httpStatus":502,"discovered":0,"operations":[
            {"key":"read","startedAtUtc":"2026-11-20T09:00:00+00:00","finishedAtUtc":"2026-11-20T09:00:01+00:00",
            "result":{"status":"failed","input":1,"output":0,"message":"Invalid JSON at line 7, byte 42."}},
            {"key":"fetch","startedAtUtc":"2026-11-20T09:00:01+00:00","finishedAtUtc":"2026-11-20T09:00:02+00:00",
            "result":{"status":"failed","message":"Provider said no.","httpStatus":502}},
            {"key":"save","startedAtUtc":"2026-11-20T09:00:02+00:00","finishedAtUtc":"2026-11-20T09:00:05+00:00",
            "result":{"status":"interrupted","message":"The attempt ended during this operation."}}]},
            {"workItemId":"{{{seed.Item}}}","step":"detail","target":"https://sentences.example/ad-1","attempt":2,
            "startedAtUtc":"2026-11-20T09:01:00+00:00","finishedAtUtc":"2026-11-20T09:02:00+00:00","outcomeType":"interrupted","message":"Worker lease expired.",
            "httpStatus":502,"discovered":0,"operations":[]}
            """.ReplaceLineEndings(string.Empty);
    }

    /// <summary>Writes one failed run with its attempts, and a processing stage whose processor this host lacks.</summary>
    private async Task<Seeded> SeedAsync(
        HttpClient client,
        string message,
        Attempt[] attempts)
    {
        var contentSource = await fixture.DeclareContentSourceAsync("sentences-" + Guid.NewGuid().ToString("N")[..12] + ".example");
        var pipeline = (await DataAsync(await client.PostAsync("/api/pipelines",
            new StringContent(JsonSerializer.Serialize(new { contentSourceId = contentSource }), Encoding.UTF8, "application/json")))).GetProperty("id").GetString()!;
        Seeded seed = new(contentSource, pipeline, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await using var connection = new NpgsqlConnection(fixture.Host.Services.GetRequiredService<IConfiguration>()["DatabaseSettings:ConnectionString"]);
        await connection.OpenAsync();
        await ExecuteAsync(connection, """
            INSERT INTO scfd.schedules(id,pipeline_id,type,mode_type,stage_options,created_at)
            VALUES(@schedule,@pipeline,'post_content_processing','manual','{"processor":"gone"}',@at)
            """, ("schedule", seed.Schedule), ("pipeline", Guid.Parse(pipeline)), ("at", Start));
        await ExecuteAsync(connection, """
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,started_at,finished_at,status,completion_reason_type,
                fetch_outcome_type,message,failed,pages,requests,bytes)
            VALUES(@run,@pipeline,'post_preview_capture','schedule',@at,@at,@at,@at + interval '5 minutes','failed','source_outcome','blocked',@message,1,2,3,4)
            """, ("run", seed.Run), ("pipeline", Guid.Parse(pipeline)), ("at", Start), ("message", message));
        await ExecuteAsync(connection, """
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,step,target,plan_ref,host_key,lane,priority,state,due_at,not_before,created_at)
            VALUES(@item,@run,@pipeline,'detail','https://sentences.example/ad-1','{}','sentences.example','default',3,'failed',@at,@at,@at)
            """, ("item", seed.Item), ("run", seed.Run), ("pipeline", Guid.Parse(pipeline)), ("at", Start));
        for (int index = 0; index < attempts.Length; index++)
            await ExecuteAsync(connection, """
                INSERT INTO scfd.step_attempts(work_item_id,attempt,run_id,operations,outcome,http_status,message,started_at,finished_at)
                VALUES(@item,@attempt,@run,@operations::jsonb,'interrupted',502,@message,@started,@finished)
                """, ("item", seed.Item), ("attempt", index + 1), ("run", seed.Run), ("operations", StoreJson.Write(attempts[index].Operations)),
                ("message", attempts[index].Message), ("started", attempts[index].Started), ("finished", attempts[index].Finished));

        return seed;
    }

    private static async Task ExecuteAsync(
        NpgsqlConnection connection,
        string sql,
        params (string Name, object Value)[] values)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in values)
            command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<JsonElement> ReadAsync(HttpClient client, string path)
    {
        using var document = JsonDocument.Parse(await BodyAsync(client, path));

        return document.RootElement.GetProperty("data").Clone();
    }

    private static async Task<string> BodyAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);

        return body;
    }

    private sealed record Seeded(
        string ContentSource,
        string Pipeline,
        Guid Schedule,
        Guid Run,
        Guid Item);

    private sealed record Attempt(
        DateTimeOffset Started,
        DateTimeOffset Finished,
        string Message,
        RunOperationModel[] Operations);
}
