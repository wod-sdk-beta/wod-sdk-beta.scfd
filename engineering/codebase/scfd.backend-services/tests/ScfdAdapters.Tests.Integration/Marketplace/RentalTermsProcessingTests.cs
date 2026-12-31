using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using Scfd.Tests.Shared;
using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.ScfdAdapters.Module.Marketplace;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace ScfdAdapters.Tests.Integration.Marketplace;

[Collection(ContentSourceDeliveryCollection.Name)]
public sealed class RentalTermsProcessingTests
{
    private const string Model = "fixture-chat";
    private const string Processor = "rental-terms@1";
    private const string ResultKey = "rental-terms@1:fixture-chat";
    private const string Text = "A 500 USD deposit is required.";

    [Fact]
    public async Task Process_ShouldStoreOnlyVerbatimRentalEvidence()
    {
        await using var host = await StartAsync();
        await using var scope = host.Provider.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var tenant = (await registry.RegisterTenantAsync(new TenantRegistration { Slug = "rental-fixture", Name = "Rental fixture" })).ValueOrThrow();
        var source = (await registry.Declarer(host.Provider).DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web("rentals.example", ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync("rentals.example") },
            ModelProcessingModeType = ModelProcessingModeType.Auto,
        })).ValueOrThrow();
        var pipeline = (await registry.DeclarePipelineAsync(ProcessPipeline(source.Id, null))).ValueOrThrow();

        var stages = scope.ServiceProvider.GetRequiredService<PipelineStages>();
        var process = (await stages.GetAllAsync(pipeline, source, CancellationToken.None)).Single(stage => stage.Type == WorkType.PostContentProcessing);

        process.ProcessorKeys.Should().Equal(Processor, ICaptureProcessor.DefaultKey);
        process.ProcessorLabels.ToDictionary(label => label.Key, label => label.Value.Text).Should().BeEquivalentTo(new Dictionary<string, string>
        {
            [ICaptureProcessor.DefaultKey] = "Saved reading", [Processor] = "Rental terms",
        });
        process.Options.Processor.Should().Be(Processor);

        var capture = await SaveAsync(scope.ServiceProvider, host.Clock, source.Id, "https://rentals.example/listing/one");

        (await RunAsync(scope.ServiceProvider, pipeline.Id)).Should().Be(RunStatus.Completed);
        host.Chat.Input.Should().Be(Text);

        await ExpectTermsAsync(host.Connection, capture);
    }

    [Fact]
    public async Task Process_ShouldRunRentalTermsOnAHavenContentSource_OnlyAfterSetupAllowsAi()
    {
        await using var host = await StartAsync();
        await using var scope = host.Provider.CreateAsyncScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var provisioner = scope.ServiceProvider.GetRequiredService<MarketplaceProvisioner>();
        var setup = (await provisioner.EnsureAsync(MarketplaceProfiles.Haven)).ValueOrThrow();
        var apartments = setup.Searches.Single(search => search.Key == "apartments-rent");
        var imports = setup.Searches.Single(search => search.Key == "domtut-apartments-rent");
        (await registry.GetContentSourceAsync(apartments.ContentSourceId)).ValueOrThrow().IsAiAllowed.Should().BeFalse("collected sources start closed to models");
        const string listing = "https://www.olx.uz/d/obyavlenie/fixture-flat-ID00001.html";
        var pipeline = (await registry.DeclarePipelineAsync(ProcessPipeline(apartments.ContentSourceId, listing))).ValueOrThrow();
        var capture = await SaveAsync(scope.ServiceProvider, host.Clock, apartments.ContentSourceId, listing);

        var runs = scope.ServiceProvider.GetRequiredService<IRunBroker>();
        var blocked = await runs.StartAsync(pipeline.Id, WorkType.PostContentProcessing);

        blocked.Should().BeOfType<Result<RunModel>.Failure>().Which.Error.Message.Should().Contain("disabled for this source");
        host.Chat.Input.Should().BeNull("a source closed to models never reaches the model");
        (await StoredAsync(host.Connection, capture)).Should().BeNull();

        (await provisioner.EnsureAsync(MarketplaceProfiles.Haven, allowAi: true)).ValueOrThrow();
        (await provisioner.EnsureAsync(MarketplaceProfiles.Haven)).ValueOrThrow();

        (await registry.GetContentSourceAsync(apartments.ContentSourceId)).ValueOrThrow().IsAiAllowed.Should().BeTrue("a later setup keeps the source open");
        (await registry.GetContentSourceAsync(imports.ContentSourceId)).ValueOrThrow().IsAiAllowed.Should().BeFalse("imports keep their consent posture");
        (await RunAsync(scope.ServiceProvider, pipeline.Id)).Should().Be(RunStatus.Completed);
        host.Chat.Input.Should().Be(Text);

        await ExpectTermsAsync(host.Connection, capture);
    }

    private static PipelineDeclaration ProcessPipeline(Guid contentSourceId, string? url) => new()
    {
        ContentSourceId = contentSourceId, Name = "Fixture rental terms", Scope = new() { Url = url },
        Schedules = [new()
        {
            Type = WorkType.PostContentProcessing, ModeType = ScheduleModeType.Manual,
            Stage = new() { BatchSize = 1, Processor = Processor, Model = Model },
        }],
    };

    private static async Task<Guid> SaveAsync(
        IServiceProvider services,
        TimeProvider clock,
        Guid contentSourceId,
        string url)
    {
        var posts = services.GetRequiredService<IPostBroker>();
        var saved = (await posts.SaveCaptureAsync(contentSourceId, null, new Capture
        {
            ExternalKey = "one", Url = url, RequestUrl = url, FinalUrl = url, CapturedAtUtc = clock.GetUtcNow(),
            Body = "listing fixture"u8.ToArray(), ContentProjection = "listing fixture",
        }, new PostEnvelope
        {
            Title = "Apartment", Text = Text, Language = new() { Code = "en" }, Type = PostType.Listing,
            Extraction = new() { NormVersion = "fixture", RulesVersion = "fixture" },
        })).ValueOrThrow();

        return saved.CaptureId ?? throw new Xunit.Sdk.XunitException("The fixture capture was not stored.");
    }

    private static async Task<RunStatus> RunAsync(IServiceProvider services, Guid pipelineId)
    {
        var runs = services.GetRequiredService<IRunBroker>();
        var run = (await runs.StartAsync(pipelineId, WorkType.PostContentProcessing)).ValueOrThrow();
        var engine = services.GetRequiredService<ScfdEngine>();
        while (await engine.ProcessNextAsync())
        {
        }

        return (await runs.GetAsync(run.Id)).ValueOrThrow().Status;
    }

    private static async Task<string?> StoredAsync(string connection, Guid capture)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT result::text FROM scfd.processing_results WHERE capture_id=@capture AND processor=@processor
            """, db);
        command.Parameters.AddWithValue("capture", capture);
        command.Parameters.AddWithValue("processor", ResultKey);

        return await command.ExecuteScalarAsync() as string;
    }

    private static async Task ExpectTermsAsync(string connection, Guid capture)
    {
        string stored = (await StoredAsync(connection, capture)).Should().BeOfType<string>().Which;
        using var result = JsonDocument.Parse(stored);
        var terms = result.RootElement.GetProperty("terms").EnumerateArray().ToArray();
        terms.Should().ContainSingle();
        terms[0].GetProperty("kind").GetString().Should().Be("deposit");
        terms[0].GetProperty("value").GetString().Should().Be("500 USD");
        terms[0].GetProperty("evidence").GetString().Should().Be("500 USD deposit");
    }

    private static async Task<Host> StartAsync()
    {
        var connection = await ContentSourcePostgres.NewDatabaseAsync();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var chat = new ScriptedChatClient();
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        services.AddScfd().Configure(options => options.ConnectionString = connection);
        services.AddFakeFiles();
        services.AddScfdFetching();
        services.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
        services.AddScfdEngine();
        services.AddScfdListingContentSources().UseEveryMarketplaceSite();
        services.AddKeyedSingleton<IChatClient>(Model, chat);
        var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateAndSyncAsync("rental-terms-fixture");

        return new(provider, connection, clock, chat);
    }

    private sealed record Host(
        ServiceProvider Provider,
        TestDatabase Connection,
        FakeTimeProvider Clock,
        ScriptedChatClient Chat)
        : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Provider.DisposeAsync();
            await Connection.DisposeAsync();
        }
    }

    private sealed class ScriptedChatClient : IChatClient
    {
        public string? Input { get; private set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            Input = messages.Single(message => message.Role == ChatRole.User).Text;
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, """
                {"terms":[
                    {"kind":"deposit","value":"500 USD","evidence":"500 USD deposit"},
                    {"kind":"utilities","value":"included","evidence":"Free electricity"},
                    {"kind":"invented","value":"yes","evidence":"500 USD deposit"},
                    {"kind":"advance_rent","value":"","evidence":"500 USD deposit"}
                ]}
                """)));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => serviceType.IsInstanceOfType(this) ? this : null;

        public void Dispose() { }
    }
}
