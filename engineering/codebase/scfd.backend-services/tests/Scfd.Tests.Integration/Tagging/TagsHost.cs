using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using System.Text;
using System.Text.Json;
using Scfd.Tests.Integration.Posts;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoD.Sdk.Beta.Be.Ai.Module;
using WoD.Sdk.Beta.Be.Ai.Prompts;
using WoD.Sdk.Beta.Be.Ai.Providers;
using WoD.Sdk.Beta.Be.Ai.Testing.Providers;
using WoD.Sdk.Beta.Be.Data.Migrations.Bespoke;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Tagging;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Integration.Tagging;

/// <summary>The module with the post-tags pass over one database, the AI module and a scripted caller.</summary>
internal sealed class TagsHost(
    ServiceProvider services,
    AsyncServiceScope scope,
    TestDatabase database,
    FakeTimeProvider clock,
    ScriptedAiModelCaller caller) : IAsyncDisposable
{
    internal const string SystemTemplate = "Tag the post against this taxonomy:\n{{taxonomy}}";
    internal const string UserTemplate =
        "{{title}}\n{{sourceCategory}}\n{{dates}}\n{{place}}\n{{postedAt}}\n{{language}}\n{{text}}";

    internal string ConnectionString => database.ConnectionString;
    internal FakeTimeProvider Clock { get; } = clock;
    internal ScriptedAiModelCaller Caller { get; } = caller;
    internal IPostBroker Posts => scope.ServiceProvider.GetRequiredService<IPostBroker>();
    internal IDeliveryBroker Delivery => scope.ServiceProvider.GetRequiredService<IDeliveryBroker>();
    internal IRegistrationBroker Registry => scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
    internal IPostTagsBroker Tags => scope.ServiceProvider.GetRequiredService<IPostTagsBroker>();
    internal IServiceProvider Scoped => scope.ServiceProvider;
    internal Guid TenantId { get; private set; }
    internal Guid ContentSourceId { get; private set; }
    internal Guid PipelineId { get; private set; }

    /// <summary>Starts a host over a fresh database.</summary>
    /// <param name="enabled">Whether <c>Scfd:Processing:Tags:Enabled</c> is set.</param>
    /// <param name="ai">Whether the host composes the AI module.</param>
    /// <param name="register">Whether to register the use case and one prompt version.</param>
    /// <param name="configure">Further registrations, such as the extraction pass.</param>
    internal static async Task<TagsHost> StartAsync(
        bool enabled = true,
        bool ai = true,
        bool register = true,
        Action<IServiceCollection>? configure = null)
    {
        var database = await ScfdTestDatabase.CreateMigratedAsync("tags");
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 11, 19, 9, 0, 0, TimeSpan.Zero));
        var caller = new ScriptedAiModelCaller(clock);
        var collection = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        collection.AddScfd().Configure(options => options.ConnectionString = database);
        collection.AddFakeFiles();
        collection.AddScfdPosts().AddScfdDelivery();
        if (ai)
        {
            collection.AddAi().Configure(options =>
            {
                options.ConnectionString = database;
                options.RetriesPerModel = 0;
                options.RetryDelay = TimeSpan.Zero;
            });
            collection.AddSingleton<IAiModelCaller>(caller);
        }
        collection.AddScfdPostTags().Configure(options => options.Enabled = enabled);
        configure?.Invoke(collection);
        var provider = collection.BuildServiceProvider(validateScopes: true);
        await provider.MigrateScfdOnStartupAsync("test");
        if (ai)
            (await provider.GetRequiredService<IMigrationSetRegistry>().GetRunner(AiModuleConstants.MigrationSetName)
                .ApplyPendingAsync("test", CancellationToken.None)).ValueOrThrow();

        var host = new TagsHost(provider, provider.CreateAsyncScope(), database, clock, caller);
        host.TenantId = (await host.Registry.RegisterTenantAsync(new TenantRegistration { Slug = "events", Name = "Events" })).ValueOrThrow().Id;
        host.ContentSourceId = await host.ContentSourceAsync("mstar.uz");
        host.PipelineId = (await host.Registry.DeclarePipelineAsync(new PipelineDeclaration
        {
            ContentSourceId = host.ContentSourceId,
            Schedules = [new ScheduleDeclaration { Type = WorkType.Capture, ModeType = ScheduleModeType.Interval, Every = TimeSpan.FromHours(1) }],
        })).ValueOrThrow().Id;
        if (ai && register)
            await host.RegisterPromptAsync();

        return host;
    }

    internal async Task<Guid> ContentSourceAsync(string handle)
    {
        return (await Registry.Declarer().DeclareContentSourceAsync(new ContentSourceRegistration
        {
            Spec = ContentSourceSpecs.Web(handle, ContentSourceReadMethod.Sitemap) with { ContentPublisherKey = await Registry.Declarer().PublisherKeyAsync(handle) },
        })).ValueOrThrow().Id;
    }

    internal async Task RegisterPromptAsync()
    {
        var prompts = Scoped.GetRequiredService<IPromptsBroker>();
        (await prompts.PutUseCaseAsync(new UseCaseModel
        {
            Key = PostTagsConstants.UseCase, PromptMode = PromptMode.Versioned, OutputSchema = PostTagsDefinition.OutputSchema,
            KeepOutputs = true,
        })).ValueOrThrow();
        (await prompts.SavePromptAsync(new PromptDraft
        {
            UseCase = PostTagsConstants.UseCase, SystemTemplate = SystemTemplate, UserTemplate = UserTemplate, By = "test",
        })).ValueOrThrow();
    }

    /// <summary>Saves a capture of <paramref name="key"/> with the given title and text, now.</summary>
    internal Task<CaptureSaveResult> SaveAsync(
        string key,
        string title,
        string text)
    {
        return SaveAsync(key, title, text, ContentSourceId, "mstar.uz");
    }

    /// <summary>Saves a capture of another source's page with the given title and text, now.</summary>
    internal Task<CaptureSaveResult> SaveAsync(
        string key,
        string title,
        string text,
        Guid contentSourceId,
        string domain)
    {
        return SaveAsync(key, contentSourceId, domain, PostStoreTests.Envelope(title, text), $"{title}\n{text}");
    }

    /// <summary>Saves a capture with the given page body; one like the last is not read again.</summary>
    internal async Task<CaptureSaveResult> SaveAsync(
        string key,
        Guid contentSourceId,
        string domain,
        PostEnvelope envelope,
        string page)
    {
        var capture = new Capture
        {
            ExternalKey = key, Url = $"https://{domain}/{key}", RequestUrl = $"https://{domain}/{key}", FinalUrl = $"https://{domain}/{key}",
            CapturedAtUtc = Clock.GetUtcNow(), Body = Encoding.UTF8.GetBytes(page), ContentProjection = page,
            HttpStatus = 200, ContentType = "text/html",
        };

        return (await Posts.SaveCaptureAsync(contentSourceId, null, capture, envelope)).ValueOrThrow();
    }

    /// <summary>Builds a schema-valid answer.</summary>
    internal static string Answer(
        string subjectType = "event",
        object[]? domains = null,
        string[]? topics = null,
        object[]? flags = null,
        string timeframe = "upcoming")
    {
        return JsonSerializer.Serialize(new
            {
                subjectType,
                domains = domains ?? [new { node = "style-fashion", primary = true }],
                topics = topics ?? ["fashion-week"],
                about = "a fashion week",
                timeframeType = timeframe,
                items = 1,
                language = "en",
                confidence = 0.9,
                titleEn = "Tashkent Fashion Week",
                flags = flags ?? [],
            });
    }

    internal async Task<T> ScalarAsync<T>(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);

        return (T)(await command.ExecuteScalarAsync())!;
    }

    public async ValueTask DisposeAsync()
    {
        await scope.DisposeAsync();
        await services.DisposeAsync();
        await database.DisposeAsync();
    }
}
