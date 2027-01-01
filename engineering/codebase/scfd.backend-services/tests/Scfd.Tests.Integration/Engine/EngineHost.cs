using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Scfd.Testing.Registration;
using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Scfd.Tests.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Scfd.Collection.Challenges;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Collection.Readers;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;
using WoD.Sdk.Beta.Be.Scfd.Tenants;
using WoD.Sdk.Beta.Be.Scfd.Sources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;

namespace Scfd.Tests.Integration.Engine;

/// <summary>Wires the real engine, PostgreSQL, parsers, posts and delivery while all fetches stay in memory.</summary>
internal sealed class EngineHost : IAsyncDisposable
{
    private readonly Action<IServiceCollection>? _configure;

    private readonly TestDatabase _database;

    private EngineHost(
        ServiceProvider services,
        TestDatabase database,
        FakeTimeProvider clock,
        FixtureFetcher fetcher,
        Action<IServiceCollection>? configure)
    {
        Services = services;
        _database = database;
        Clock = clock;
        Fetcher = fetcher;
        _configure = configure;
    }

    internal ServiceProvider Services { get; private set; }
    internal string ConnectionString => _database.ConnectionString;
    internal FakeTimeProvider Clock { get; }
    internal FixtureFetcher Fetcher { get; }

    internal static async Task<EngineHost> StartAsync(Action<IServiceCollection>? configure = null)
    {
        var database = await ScfdTestDatabase.CreateMigratedAsync("engine");
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 10, 27, 10, 0, 0, TimeSpan.Zero));
        var fetcher = new FixtureFetcher(clock);
        var provider = BuildServices(database, clock, fetcher, configure);
        await provider.MigrateScfdOnStartupAsync("engine-fixtures");

        return new(provider, database, clock, fetcher, configure);
    }

    internal async Task RestartAsync()
    {
        // A restarted host loads the same packages, so the sources it could collect from stay eligible.
        var eligible = Services.GetRequiredService<EligibleContentSources>().Ids;
        await Services.DisposeAsync();
        Services = BuildServices(ConnectionString, Clock, Fetcher, _configure);
        await Services.MigrateScfdOnStartupAsync("engine-fixtures");
        foreach (var contentSourceId in eligible)
            Services.MakeContentSourceEligible(contentSourceId);
    }

    /// <summary>Builds the services of another worker process over the same database, clock and pages.</summary>
    /// <param name="name">The name its connections carry.</param>
    /// <returns>The services, with the sources of this host eligible; the caller disposes them.</returns>
    internal ServiceProvider NewProcess(string name)
    {
        var services = BuildServices(new NpgsqlConnectionStringBuilder(ConnectionString) { ApplicationName = name }.ConnectionString, Clock, Fetcher, _configure);
        foreach (var contentSourceId in Services.GetRequiredService<EligibleContentSources>().Ids)
            services.MakeContentSourceEligible(contentSourceId);

        return services;
    }

    private static ServiceProvider BuildServices(
        string connection,
        FakeTimeProvider clock,
        FixtureFetcher fetcher,
        Action<IServiceCollection>? configure)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        services.AddScfd().Configure(options => options.ConnectionString = connection);
        services.AddFakeFiles();
        AddOfflineEngine(services, fetcher);
        configure?.Invoke(services);
        return services.BuildServiceProvider(validateScopes: true);
    }

    /// <summary>Adds the engine, readers, posts and delivery over a fetcher that stays in memory.</summary>
    /// <param name="services">The host's services, with the module, its clock and its Files store.</param>
    /// <param name="fetcher">The fetcher every page request goes to.</param>
    internal static void AddOfflineEngine(IServiceCollection services, FixtureFetcher fetcher)
    {
        services.AddSingleton<IPageFetcher>(fetcher).AddSingleton<IFetchClientFactory, NoNetworkClients>()
            .AddSingleton<IChallengeDetector, NoChallenges>();
        services.AddScfdReaders().BindEveryGenericReader();
        services.AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
        services.AddScfdEngine().Configure(options => options.LeaseDuration = TimeSpan.FromSeconds(30));
    }

    internal async Task<(Guid TenantId, Guid PipelineId, Guid SubscriptionId)> RegisterAsync(
        string host = "mstar.uz",
        ContentSourceReadMethod readMethod = ContentSourceReadMethod.Sitemap,
        IReadOnlyList<ScheduleDeclaration>? schedules = null,
        PipelineScope? pipelineScope = null,
        PipelineLimits? limits = null)
    {
        using var scope = Services.CreateScope();
        var registry = scope.ServiceProvider.GetRequiredService<IRegistrationBroker>();
        var tenant = Data(await registry.RegisterTenantAsync(new() { Slug = "tenant-" + Guid.NewGuid().ToString("N")[..8], Name = "Fixture consumer" }));
        // One shared pool holds one source per handle: a second registration of the same site reuses it.
        var source = Data(await registry.GetAllContentSourcesAsync()).FirstOrDefault(existing => existing.PlatformInstanceType == PlatformInstanceType.Other && existing.ReadMethod == readMethod
                && string.Equals(existing.Url.IdnHost, host, StringComparison.OrdinalIgnoreCase))
            ?? Data(await registry.Declarer(Services).DeclareContentSourceAsync(new()
            {
                Spec = ContentSourceSpecs.Web(host, readMethod) with { ContentPublisherKey = await registry.Declarer().PublisherKeyAsync(host) },
            }));
        var pipeline = Data(await registry.DeclarePipelineAsync(new()
        {
            ContentSourceId = source.Id, Name = "Offline fixture", Schedules = schedules ?? [],
            Scope = pipelineScope, Limits = limits ?? new(),
        }));
        var subscription = Data(await scope.ServiceProvider.GetRequiredService<IDeliveryBroker>().SubscribeAsync(new()
        {
            TenantId = tenant.Id, PipelineId = pipeline.Id,
            Schema = "wod.event.v1", BackfillModeType = BackfillModeType.None,
        }));

        return (tenant.Id, pipeline.Id, subscription.Id);
    }

    internal async Task<bool> ProcessAsync(CancellationToken cancellationToken = default)
    {
        using var scope = Services.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<ScfdEngine>().ProcessNextAsync(cancellationToken);
    }

    internal async Task<int> DrainAsync()
    {
        var processed = 0;
        while (await ProcessAsync())
            if (++processed > 50) throw new InvalidOperationException("The fixture queue did not drain.");

        return processed;
    }

    internal async Task<T> ScalarAsync<T>(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        await using var reader = await command.ExecuteReaderAsync();

        if (!await reader.ReadAsync()) throw new InvalidOperationException("The fixture scalar returned no row.");

        return reader.GetFieldValue<T>(0);
    }

    internal async Task ExecuteAsync(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        await command.ExecuteNonQueryAsync();
    }

    internal static T Data<T>(Result<T> result) where T : notnull
    {
        return result is Result<T>.Success success
            ? success.Value : throw new InvalidOperationException(((Result<T>.Failure)result).Error.Message);
    }

    public async ValueTask DisposeAsync()
    {
        await Services.DisposeAsync();
        await _database.DisposeAsync();
    }

    internal sealed class FixtureFetcher(TimeProvider clock) : IPageFetcher
    {
        private readonly ConcurrentDictionary<string, Func<FetchRequest, CancellationToken, Task<FetchResponse>>> _responses = new();
        internal ConcurrentQueue<string> Calls { get; } = [];

        internal void Set(string url, Func<FetchRequest, CancellationToken, Task<FetchResponse>> response)
        {
            _responses[url] = response;
        }

        internal void Set(
            string url,
            string body,
            string contentType = "text/html",
            int status = 200)
        {
            Set(url, (_, _) => Task.FromResult(Response(url, body, contentType, status)));
        }

        internal FetchResponse Response(
            string url,
            string body,
            string contentType = "text/html",
            int status = 200)
        {
            return new()
            {
                OutcomeType = status is 404 or 410 ? FetchOutcomeType.Gone : FetchOutcomeType.Ok,
                ResourceUsage = new() { Requests = 1, Bytes = Encoding.UTF8.GetByteCount(body) },
                Document = new FetchedDocument
                {
                    RequestUrl = new(url), FinalUrl = new(url), StatusCode = status, ContentType = contentType,
                    Body = Encoding.UTF8.GetBytes(body), FetchedAtUtc = clock.GetUtcNow(),
                },
            };
        }

        public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
        {
            Calls.Enqueue(request.Uri.AbsoluteUri);
            return _responses.TryGetValue(request.Uri.AbsoluteUri, out var response) ? response(request, cancellationToken)
                : throw new InvalidOperationException("Unexpected fixture fetch: " + request.Uri.AbsoluteUri);
        }
    }

    internal sealed class NoNetworkClients : IFetchClientFactory
    {
        public HttpClient CreateClient(CookieContainer? cookies = null)
        {
            return new(new NoNetworkHandler());
        }
    }

    private sealed class NoNetworkHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            throw new InvalidOperationException("The fixture must not send real HTTP requests.");
        }
    }

    private sealed class NoChallenges : IChallengeDetector
    {
        public string Key => "fixture";

        public ChallengeVerdict? Detect(ChallengeProbe probe)
        {
            return null;
        }
    }
}
