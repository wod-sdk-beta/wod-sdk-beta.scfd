using System.Net;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Errors;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Persistence;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Steps.Enums;
using static Scfd.Tests.Shared.ApiResponses;

namespace Scfd.Tests.E2E;

/// <summary>A run's stored sentences are said in the reader's language; an English answer stays as stored.</summary>
[Collection(ScfdApiCollection.Name)]
public sealed class RunSentenceEndpointTests(ScfdApiFixture fixture)
{
    private const string Outside = "Provider said no.";

    private static readonly DateTimeOffset Start = new(2026, 11, 20, 9, 0, 0, TimeSpan.Zero);

    private static readonly LocalizableText Stopped = RunStepTexts.Pair.ToText(
        [("first", RunStepTexts.ClaimedOut.ToText([("count", 3)])), ("second", RunStepTexts.LeaseExpired.ToText())]);

    [Theory]
    [InlineData(null)]
    [InlineData("en-US, ru;q=0.5")]
    [InlineData("de")]
    public async Task English_ShouldAnswerTheSameBytesAsBefore_ForRunsAttemptsOperationsRefusalsAndReadiness(string? acceptLanguage)
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var seed = await SeedAsync(client, Stopped, Attempts());

        (await BodyAsync(client, $"/api/runs/{seed.Run}", acceptLanguage)).Should().Be("{\"data\":" + Run(seed) + "}");
        (await BodyAsync(client, $"/api/runs?pipelineId={seed.Pipeline}", acceptLanguage)).Should().Be("{\"data\":[" + Run(seed) + "]}");
        (await BodyAsync(client, $"/api/runs/{seed.Run}/audit", acceptLanguage)).Should().Be("{\"data\":[" + Attempts(seed) + "]}");
        Refusal(await ReadAsync(client, "/api/content-sources/overview", acceptLanguage), seed).GetRawText().Should().Be(
            """{"at":"2026-11-20T09:05:00+00:00","outcomeType":"blocked","message":"The item was claimed 3 times without finishing; it is not claimed again. Worker lease expired."}""");
        var stages = await ReadAsync(client, $"/api/pipelines/{seed.Pipeline}/stages", acceptLanguage);
        stages[0].GetProperty("runs").GetRawText().Should().Be($"[{Run(seed)}]");
        Processing(stages).GetProperty("readinessError").GetRawText().Should().Be("\"The capture processor is unavailable.\"");
    }

    [Theory]
    [InlineData("ru", "Задание брали в работу 3 раза, но оно не завершилось; больше его брать не будут. Обработчик заданий не ответил вовремя.")]
    [InlineData("uz", "Ish 3 marta olindi, lekin tugamadi; u boshqa olinmaydi. Bajaruvchi o'z vaqtida javob bermadi.")]
    public async Task Sentences_ShouldBeInTheReadersLanguage_WhereverARunIsRead(string language, string stopped)
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        var seed = await SeedAsync(client, Stopped, Attempts());

        (await ReadAsync(client, $"/api/runs/{seed.Run}", language)).GetProperty("message").GetString().Should().Be(stopped);
        (await ReadAsync(client, $"/api/runs?pipelineId={seed.Pipeline}", language))[0].GetProperty("message").GetString().Should().Be(stopped);
        (await ReadAsync(client, $"/api/content-sources/{seed.ContentSource}/runs", language)).GetProperty("items")[0].GetProperty("message").GetString()
            .Should().Be(stopped);
        Refusal(await ReadAsync(client, "/api/content-sources/overview", language), seed).GetProperty("message").GetString().Should().Be(stopped);
        var stages = await ReadAsync(client, $"/api/pipelines/{seed.Pipeline}/stages", language);
        Processing(stages).GetProperty("readinessError").GetString().Should().Be(EngineErrorTexts.ProcessorMissing.Translations[language]);
        stages[0].GetProperty("runs")[0].GetProperty("message").GetString().Should().Be(stopped, "a stage carries its runs");

        var attempts = await ReadAsync(client, $"/api/runs/{seed.Run}/audit", language);
        Messages(attempts).Should().Equal(RunStepTexts.LeaseExpired.Translations[language], "Worker lease expired.");
        Messages(attempts[0].GetProperty("operations"), "result").Should().Equal(
            RunStepTexts.JsonInvalidAt.Translations[language].Replace("{line}", "7").Replace("{offset}", "42"), Outside, RunStepTexts.OperationLeftOpen.Translations[language]);
    }

    [Fact]
    public async Task Sentence_ShouldStayEnglish_WhenItsKeyLeftTheCodeOrNeverWas()
    {
        using var client = fixture.CreateClient(ScfdApiFixture.OperatorKey);
        LocalizableText[] kept =
        [
            new("The kettle is cold.", "runs.kettle_cold", null),
            new("The kettle holds 3 cups.", "runs.kettle_cups", new Dictionary<string, object?> { ["cups"] = 3 }),
            // The text took another argument when the row was written.
            new("The item was claimed often.", RunStepTexts.ClaimedOut.Key, new Dictionary<string, object?> { ["times"] = 3 }),
            RunStepTexts.Pair.ToText([("first", new LocalizableText("The kettle is cold.", "runs.kettle_cold", null)), ("second", RunStepTexts.LeaseExpired.ToText())]),
            new(Outside),
        ];

        foreach (var sentence in kept)
        {
            var seed = await SeedAsync(client, sentence, [new(Start, Start.AddSeconds(1), sentence, [new("fetch", Start, Start.AddSeconds(1), new(Message: sentence))])]);

            foreach (var language in new[] { "ru", "uz", null })
            {
                (await ReadAsync(client, $"/api/runs/{seed.Run}", language)).GetProperty("message").GetString().Should().Be(sentence.Text);
                var attempts = await ReadAsync(client, $"/api/runs/{seed.Run}/audit", language);
                Messages(attempts).Should().Equal(sentence.Text);
                Messages(attempts[0].GetProperty("operations"), "result").Should().Equal(sentence.Text);
            }
        }
    }

    /// <summary>One attempt with every kind of operation, and one written before a sentence kept its key.</summary>
    private static Attempt[] Attempts() =>
    [
        new(Start, Start.AddSeconds(5), RunStepTexts.LeaseExpired.ToText(),
        [
            new("read", Start, Start.AddSeconds(1), new(StepOperationStatus.Failed, 1, 0, RunStepTexts.JsonInvalidAt.ToText([("line", 7), ("offset", 42)]))),
            new("fetch", Start.AddSeconds(1), Start.AddSeconds(2), new(StepOperationStatus.Failed, Message: Outside, HttpStatus: 502)),
            new("save", Start.AddSeconds(2)),
        ]),
        new(Start.AddMinutes(1), Start.AddMinutes(2), "Worker lease expired.", []),
    ];

    private static JsonElement Refusal(JsonElement overview, Seeded seed) => overview.EnumerateArray()
        .Single(source => source.GetProperty("contentSourceId").GetString() == seed.ContentSource).GetProperty("health").GetProperty("lastRefusal");

    private static JsonElement Processing(JsonElement stages) => stages.EnumerateArray().Single(stage => stage.GetProperty("type").GetString() == "postContentProcessing");

    /// <summary>The seeded run as the API answered it when a run kept its English sentence alone.</summary>
    private static string Run(Seeded seed) => $$$"""
        {"id":"{{{seed.Run}}}","pipelineId":"{{{seed.Pipeline}}}","type":"postPreviewCapture","triggerType":"schedule","status":"failed",
        "queuedAtUtc":"2026-11-20T09:00:00+00:00","startedAtUtc":"2026-11-20T09:00:00+00:00","finishedAtUtc":"2026-11-20T09:05:00+00:00",
        "discovered":0,"captured":0,"unchanged":0,"failed":1,"pages":2,"requests":3,"bytes":4,"fetchOutcomeType":"blocked","completionReasonType":"sourceOutcome",
        "message":"The item was claimed 3 times without finishing; it is not claimed again. Worker lease expired.","isAttentionNeeded":true}
        """.ReplaceLineEndings(string.Empty);

    /// <summary>The seeded attempts and their operations as the API answered them then.</summary>
    private static string Attempts(Seeded seed) => $$$"""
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

    private static IEnumerable<string?> Messages(JsonElement rows, string? holder = null) => rows.EnumerateArray()
        .Select(row => (holder is null ? row : row.GetProperty(holder)).GetProperty("message").GetString()).ToArray();

    /// <summary>Writes one failed run with its attempts, and a processing stage whose processor this host lacks.</summary>
    private async Task<Seeded> SeedAsync(
        HttpClient client,
        LocalizableText message,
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
            """, message, ("schedule", seed.Schedule), ("pipeline", Guid.Parse(pipeline)), ("at", Start));
        await ExecuteAsync(connection, """
            INSERT INTO scfd.runs(id,pipeline_id,type,trigger_type,scheduled_for,queued_at,started_at,finished_at,status,completion_reason_type,
                fetch_outcome_type,message,message_key,message_args,failed,pages,requests,bytes)
            VALUES(@run,@pipeline,'post_preview_capture','schedule',@at,@at,@at,@at + interval '5 minutes','failed','source_outcome','blocked',@message,@key,@args::jsonb,1,2,3,4)
            """, message, ("run", seed.Run), ("pipeline", Guid.Parse(pipeline)), ("at", Start));
        await ExecuteAsync(connection, """
            INSERT INTO scfd.work_item(id,run_id,pipeline_id,step,target,plan_ref,host_key,lane,priority,state,due_at,not_before,created_at)
            VALUES(@item,@run,@pipeline,'detail','https://sentences.example/ad-1','{}','sentences.example','default',3,'failed',@at,@at,@at)
            """, message, ("item", seed.Item), ("run", seed.Run), ("pipeline", Guid.Parse(pipeline)), ("at", Start));
        for (int index = 0; index < attempts.Length; index++)
            await ExecuteAsync(connection, """
                INSERT INTO scfd.step_attempts(work_item_id,attempt,run_id,operations,outcome,http_status,message,message_key,message_args,started_at,finished_at)
                VALUES(@item,@attempt,@run,@operations::jsonb,'interrupted',502,@message,@key,@args::jsonb,@started,@finished)
                """, attempts[index].Message, ("item", seed.Item), ("attempt", index + 1), ("run", seed.Run),
                ("operations", StoredOperation.Write(attempts[index].Operations)), ("started", attempts[index].Started), ("finished", attempts[index].Finished));

        return seed;
    }

    private static async Task ExecuteAsync(
        NpgsqlConnection connection,
        string sql,
        LocalizableText message,
        params (string Name, object Value)[] values)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        (string? key, string? arguments) = StoredSentence.Columns(message);
        if (sql.Contains("@message", StringComparison.Ordinal))
            foreach (var (name, value) in new[] { ("message", message.Text), ("key", key), ("args", arguments) })
                command.Parameters.AddWithValue(name, NpgsqlTypes.NpgsqlDbType.Text, value ?? (object)DBNull.Value);
        foreach (var (name, value) in values)
            command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<JsonElement> ReadAsync(
        HttpClient client,
        string path,
        string? acceptLanguage)
    {
        using var document = JsonDocument.Parse(await BodyAsync(client, path, acceptLanguage));

        return document.RootElement.GetProperty("data").Clone();
    }

    private static async Task<string> BodyAsync(
        HttpClient client,
        string path,
        string? acceptLanguage)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (acceptLanguage is not null)
            request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage).Should().BeTrue();
        using var response = await client.SendAsync(request);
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
        LocalizableText Message,
        RunOperationModel[] Operations);
}
