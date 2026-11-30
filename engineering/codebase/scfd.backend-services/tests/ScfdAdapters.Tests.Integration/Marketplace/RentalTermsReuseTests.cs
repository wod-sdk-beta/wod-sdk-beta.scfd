using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using ScfdAdapters.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoW.Two.Sdk.Beta.Be.Ai.Inferences;
using WoW.Two.Sdk.Beta.Be.Ai.Prompts;
using WoW.Two.Sdk.Beta.Be.Ai.Runs;
using WoW.Two.Sdk.Beta.Be.Foundation.Results;
using WoW.Two.Sdk.Beta.Be.Scfd.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Engine;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Posts;
using WoW.Two.Sdk.Beta.Be.Scfd.Module.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Pipelines;
using WoW.Two.Sdk.Beta.Be.Scfd.Posts;
using WoW.Two.Sdk.Beta.Be.Sources.Readers;
using WoW.Two.Sdk.Beta.Be.Scfd.Registration;
using WoW.Two.Sdk.Beta.Be.Scfd.Runs;
using WoW.Two.Sdk.Beta.Be.ScfdAdapters.Marketplace;

namespace ScfdAdapters.Tests.Integration.Marketplace;

/// <summary>rental-terms@2 over PostgreSQL: a newer capture whose description did not change keeps the earlier answer
/// without a model call; a changed description is sent again.</summary>
[Collection(SourceDeliveryCollection.Name)]
public sealed class RentalTermsReuseTests
{
    private const string Route = "fixture/lease-model";
    private const int PromptVersion = 17;
    private const string ResultKey = "rental-terms@2:fixture/lease-model:prompt-17";
    private const string Listing = "https://www.olx.uz/d/obyavlenie/fixture-flat-ID00002.html";
    private const string Description = "Depozit olinmaydi.";
    private const string Changed = "Depozit olinmaydi. Kommunal to'lovlar alohida.";

    [Fact]
    public async Task Process_ShouldReuseTheAnswerForAnUnchangedDescriptionUnderANewCapture_AndCallTheModelForAChangedOne()
    {
        await using var host = await StartAsync();
        await using var scope = host.Provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var registry = services.GetRequiredService<IRegistrationBroker>();
        var setup = Value(await services.GetRequiredService<MarketplaceProvisioner>().EnsureAsync(MarketplaceProfiles.Haven, allowAi: true));
        var apartments = setup.Searches.Single(search => search.Key == "apartments-rent");
        var pipeline = Value(await registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContainerId = setup.ContainerId, SourceId = apartments.SourceId, Name = "Fixture rental terms v2", Scope = new() { Url = Listing },
            Schedules = [new()
            {
                Kind = WorkKind.PostContentProcessing, Mode = ScheduleMode.Manual,
                Stage = new() { BatchSize = 1, Processor = RentalTermsDefinition.ProcessorKey, Model = Route, PromptVersion = PromptVersion },
            }],
        }));

        var first = await SaveAsync(services, host.Clock, setup.ContainerId, apartments.SourceId, "projection one", Description);
        (await RunAsync(services, pipeline.Id)).Should().Be(RunStatus.Completed);

        host.Runner.Requests.Should().ContainSingle("the first capture's description is new");
        using var answered = JsonDocument.Parse((await StoredAsync(host.Connection, first.CaptureId)).Should().BeOfType<string>().Which);
        answered.RootElement.GetProperty("descriptionHash").GetString().Should().Be(Sha256(Description));

        // A price or photo edit makes a new capture whose description is the same.
        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = await SaveAsync(services, host.Clock, setup.ContainerId, apartments.SourceId, "projection two", Description);
        second.CaptureId.Should().NotBe(first.CaptureId);
        (await RunAsync(services, pipeline.Id)).Should().Be(RunStatus.Completed);

        host.Runner.Requests.Should().ContainSingle("an unchanged description reuses the stored answer");
        using var reused = JsonDocument.Parse((await StoredAsync(host.Connection, second.CaptureId)).Should().BeOfType<string>().Which);
        reused.RootElement.GetProperty("descriptionHash").GetString().Should().Be(Sha256(Description));
        reused.RootElement.GetProperty("schema").GetString().Should().Be(RentalTermsDefinition.ProcessorKey);
        reused.RootElement.GetProperty("fromCache").GetBoolean().Should().BeTrue();
        reused.RootElement.GetProperty("fields").GetRawText().Should().Be(answered.RootElement.GetProperty("fields").GetRawText());
        reused.RootElement.GetProperty("inferences")[0].GetProperty("id").GetGuid().Should().Be(host.Runner.InferenceId);

        var processed = Value(await services.GetRequiredService<IPostProcessingBroker>().ListAsync(setup.ContainerId, second.PostId));
        var current = processed.Single(result => result.CaptureId == second.CaptureId);
        current.IsCurrent.Should().BeTrue();
        current.Processor.Should().Be(ResultKey);
        current.Output!.Value.GetProperty("fields").EnumerateArray().Single(field => field.GetProperty("key").GetString() == "deposit")
            .GetProperty("status").GetString().Should().Be("absent");

        host.Clock.Advance(TimeSpan.FromMinutes(1));
        var third = await SaveAsync(services, host.Clock, setup.ContainerId, apartments.SourceId, "projection three", Changed);
        (await RunAsync(services, pipeline.Id)).Should().Be(RunStatus.Completed);

        host.Runner.Requests.Should().HaveCount(2, "a changed description is sent to the model");
        host.Runner.Requests[1].Variables["description"].Should().Be(Changed);
        using var fresh = JsonDocument.Parse((await StoredAsync(host.Connection, third.CaptureId)).Should().BeOfType<string>().Which);
        fresh.RootElement.GetProperty("descriptionHash").GetString().Should().Be(Sha256(Changed));
        fresh.RootElement.GetProperty("fromCache").GetBoolean().Should().BeFalse();
    }

    private static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static async Task<(Guid CaptureId, Guid PostId)> SaveAsync(IServiceProvider services, TimeProvider clock, Guid containerId,
        Guid sourceId, string projection, string text)
    {
        var saved = Value(await services.GetRequiredService<IPostBroker>().SaveCaptureAsync(containerId, sourceId, null, new Capture
        {
            ExternalKey = "ID00002", Url = Listing, RequestUrl = Listing, FinalUrl = Listing, CapturedAtUtc = clock.GetUtcNow(),
            Body = Encoding.UTF8.GetBytes(projection), ContentProjection = projection,
        }, new PostEnvelope
        {
            Title = "Apartment", Text = text, Language = new() { Code = "uz" }, Kind = PostKind.Listing,
            Extraction = new() { NormVersion = "fixture", RulesVersion = "fixture" },
        }));

        return (saved.CaptureId ?? throw new Xunit.Sdk.XunitException("The fixture capture was not stored."), saved.Post.Id);
    }

    private static async Task<RunStatus> RunAsync(IServiceProvider services, Guid pipelineId)
    {
        var runs = services.GetRequiredService<IRunBroker>();
        var run = Value(await runs.StartAsync(pipelineId, WorkKind.PostContentProcessing));
        var engine = services.GetRequiredService<ScfdEngine>();
        while (await engine.ProcessNextAsync())
        {
        }

        return Value(await runs.GetAsync(run.Id)).Status;
    }

    private static async Task<string?> StoredAsync(string connection, Guid capture)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT result::text FROM scfd.processing_results WHERE capture_id=@capture AND processor=@processor", db);
        command.Parameters.AddWithValue("capture", capture);
        command.Parameters.AddWithValue("processor", ResultKey);

        return await command.ExecuteScalarAsync() as string;
    }

    private static async Task<Host> StartAsync()
    {
        string connection = await SourcePostgres.NewDatabaseAsync();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var runner = new ScriptedRunner(JsonSerializer.Serialize(new
        {
            deposit = new { status = "absent", claims = new[] { new { evidence = "Depozit olinmaydi", value = (object?)null } } },
            minimumStay = new { status = "unknown", claims = Array.Empty<object>() },
            advanceRent = new { status = "unknown", claims = Array.Empty<object>() },
            utilities = new { status = "unknown", claims = Array.Empty<object>() },
        }));
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        services.AddScfd().Configure(options => options.ConnectionString = connection);
        services.AddScfdFetching();
        services.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
        services.AddScfdEngine();
        services.AddScfdListingSources();
        services.Configure<RentalTermsOptions>(options => options.Models = [Route]);
        services.AddSingleton<IAiRunner>(runner);
        services.AddSingleton<IPromptsBroker>(new ScriptedPrompts());
        var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("rental-terms-reuse-fixture");

        return new(provider, connection, clock, runner);
    }

    private static T Value<T>(Result<T> result) where T : notnull => result is Result<T>.Success { Value: var value }
        ? value : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);

    private sealed record Host(ServiceProvider Provider, string Connection, FakeTimeProvider Clock, ScriptedRunner Runner)
        : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Provider.DisposeAsync();
    }

    private sealed class ScriptedRunner(string output) : IAiRunner
    {
        internal Guid InferenceId { get; } = Guid.NewGuid();
        internal List<AiRunRequest> Requests { get; } = [];

        public Task<Result<AiRunModel>> RunAsync(AiRunRequest request, CancellationToken cancellationToken = default)
        {
            Requests.Add(request);
            return Task.FromResult(Result<AiRunModel>.Ok(new()
            {
                Outcome = AiOutcome.Succeeded,
                Output = output,
                Attempts = [new InferenceModel
                {
                    Id = InferenceId, AtUtc = DateTimeOffset.UnixEpoch, UseCase = RentalTermsDefinition.UseCase,
                    PromptVersion = PromptVersion, PromptHash = "prompt-hash", Provider = "fixture", Model = "lease-model", Attempt = 1,
                    Outcome = AiOutcome.Succeeded, InputHash = "input-hash", InputTokens = 120, OutputTokens = 21,
                    CostMicroUsd = 123, Priced = true, LatencyMs = 170,
                }],
            }));
        }
    }

    private sealed class ScriptedPrompts : IPromptsBroker
    {
        public Task<Result<UseCaseModel>> GetUseCaseAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<UseCaseModel>.Ok(new()
            {
                Key = key, PromptMode = PromptMode.Versioned, OutputSchema = RentalTermsDefinition.OutputSchema, KeepOutputs = false,
            }));

        public Task<Result<PromptModel>> ResolveAsync(string useCase, string model, int? version = null, string? label = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Result<PromptModel>.Ok(new()
            {
                Id = Guid.NewGuid(), UseCase = useCase, Version = PromptVersion, ContentHash = "prompt-hash",
                SystemTemplate = "fixture", UserTemplate = "{{description}}",
            }));

        public Task<Result<UseCaseModel>> PutUseCaseAsync(UseCaseModel useCase, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<Result<IReadOnlyList<UseCaseModel>>> ListUseCasesAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<Result<PromptModel>> SavePromptAsync(PromptDraft draft, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<Result<IReadOnlyList<PromptModel>>> ListPromptsAsync(string useCase, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<Result<PromptLabelModel>> MoveLabelAsync(string useCase, string label, int version, string? by = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<Result<IReadOnlyList<PromptLabelModel>>> ListLabelsAsync(string useCase, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
