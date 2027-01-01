using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
using Scfd.Tests.Shared;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Enums;
using WoD.Sdk.Beta.Be.Eca.ContentSources.Models;
using WoD.Sdk.Beta.Be.Files.Store;
using WoD.Sdk.Beta.Be.Files.Testing.Fakes;
using WoD.Sdk.Beta.Be.Files.Uploads;
using WoD.Sdk.Beta.Be.Foundation.Results;
using WoD.Sdk.Beta.Be.Omd.Organizations.Models;
using WoD.Sdk.Beta.Be.Platforms.Enums;
using WoD.Sdk.Beta.Be.Scfd.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Posts;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Capabilities;
using WoD.Sdk.Beta.Be.Scfd.Module;
using WoD.Sdk.Beta.Be.Scfd.Module.Delivery;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Module.Extraction;
using WoD.Sdk.Beta.Be.Scfd.Module.Posts;
using WoD.Sdk.Beta.Be.Scfd.Module.Readers;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources;
using WoD.Sdk.Beta.Be.Scfd.Module.Sources.Services;

namespace ScfdAdapters.Tests.Integration.Setup;

/// <summary>One boot of the source host over a test database, as a verb's process sees it after its startup sync.</summary>
internal sealed class SetupHost : IAsyncDisposable
{
    /// <summary>Holds the key of the publisher of the two sources no setup provisions.</summary>
    internal const string UnrelatedPublisher = "unrelated";

    private TestDatabase? _owned;

    private SetupHost(
        ServiceProvider provider,
        string connectionString,
        FakeTimeProvider clock)
    {
        Provider = provider;
        ConnectionString = connectionString;
        Clock = clock;
    }

    /// <summary>Gets the host's container.</summary>
    internal ServiceProvider Provider { get; }

    /// <summary>Gets the connection string of the test database.</summary>
    internal string ConnectionString { get; }

    /// <summary>Gets the clock the host's rows are stamped with.</summary>
    internal FakeTimeProvider Clock { get; }

    /// <summary>Gets the sources this host may collect from, as its sync left them.</summary>
    internal IReadOnlySet<Guid> EligibleSourceIds => Provider.GetRequiredService<EligibleContentSources>().Ids;

    /// <summary>Creates a migrated test database for hosts that share it; the test disposes it.</summary>
    internal static Task<TestDatabase> NewDatabaseAsync()
    {
        return ContentSourcePostgres.NewDatabaseAsync();
    }

    /// <summary>Starts a clock a test moves on between two setups.</summary>
    internal static FakeTimeProvider NewClock()
    {
        return new(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero));
    }

    /// <summary>Boots the host: the engine, the catalog, its own composition, then migrates and syncs.</summary>
    /// <param name="connectionString">The test database; a second boot over the same one is a restart.</param>
    /// <param name="clock">The clock the host's rows are stamped with.</param>
    /// <param name="compose">The sources and packages this boot loads.</param>
    internal static async Task<SetupHost> StartAsync(
        string connectionString,
        FakeTimeProvider clock,
        Action<IServiceCollection> compose)
    {
        var services = new ServiceCollection().AddLogging().AddSingleton<TimeProvider>(clock);
        services.AddScfd().Configure(options => options.ConnectionString = connectionString);
        services.AddFakeFiles();
        services.AddScfdFetching();
        services.AddScfdReaders().AddScfdExtraction().AddScfdPosts().AddScfdDelivery();
        services.AddScfdEngine();
        services.AddScfdContentSources();
        compose(services);
        var provider = services.BuildServiceProvider(validateScopes: true);
        await provider.MigrateAndSyncAsync("setup-rules-fixture");

        return new SetupHost(provider, connectionString, clock);
    }

    /// <summary>Boots such a host over a database of its own, which goes when the host does.</summary>
    /// <param name="clock">The clock the host's rows are stamped with.</param>
    /// <param name="compose">The sources and packages this boot loads.</param>
    internal static async Task<SetupHost> StartAsync(FakeTimeProvider clock, Action<IServiceCollection> compose)
    {
        var database = await NewDatabaseAsync();
        var host = await StartAsync(database, clock, compose);
        host._owned = database;

        return host;
    }

    /// <summary>Composes a boot over a Files store that outlives it, so a restart finds the logos it uploaded.</summary>
    /// <param name="files">The store every boot of the database shares.</param>
    /// <param name="compose">The sources and packages this boot loads.</param>
    internal static Action<IServiceCollection> Sharing(InMemoryFiles files, Action<IServiceCollection> compose)
    {
        return services =>
        {
            services.Replace(ServiceDescriptor.Singleton<IFileStoreBroker>(files.Store));
            services.Replace(ServiceDescriptor.Singleton<IFileUploadsBroker>(files.Uploads));
            compose(services);
        };
    }

    /// <summary>Adds a package of two sources that no setup provisions, to show setup leaves them alone.</summary>
    /// <param name="services">The host's services.</param>
    internal static IServiceCollection AddUnrelatedPackage(IServiceCollection services)
    {
        return services.AddTestContentPackage(
            UnrelatedPublisher, "Unrelated publisher",
            [
                UnrelatedSpec("unrelated_a", "https://a.unrelated.example/"),
                UnrelatedSpec("unrelated_b", "https://b.unrelated.example/"),
            ]);
    }

    /// <summary>Runs one call on a service resolved in a scope of its own, as one invocation of a verb does.</summary>
    /// <typeparam name="TService">The service's type.</typeparam>
    /// <typeparam name="T">The call's answer.</typeparam>
    /// <param name="call">The call.</param>
    internal async Task<T> RunAsync<TService, T>(Func<TService, Task<T>> call)
        where TService : notnull
    {
        await using var scope = Provider.CreateAsyncScope();

        return await call(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>Runs one call that answers a result, and fails the test on a failure.</summary>
    /// <typeparam name="TService">The service's type.</typeparam>
    /// <typeparam name="T">The result's value.</typeparam>
    /// <param name="call">The call.</param>
    internal async Task<T> ValueAsync<TService, T>(Func<TService, Task<Result<T>>> call)
        where TService : notnull
        where T : notnull
    {
        var result = await RunAsync(call);

        return result is Result<T>.Success success ? success.Value
            : throw new Xunit.Sdk.XunitException(((Result<T>.Failure)result).Error.Message);
    }

    /// <summary>Queues what is due, as the worker's scheduler pass does; returns the count it reports.</summary>
    internal Task<int> TickAsync()
    {
        return RunAsync<ScfdEngine, int>(engine => engine.QueueDueAsync());
    }

    /// <summary>Claims and runs one item, a pacing gap later; false when none can be claimed.</summary>
    internal Task<bool> WorkAsync()
    {
        Clock.Advance(TimeSpan.FromSeconds(3));

        return RunAsync<ScfdEngine, bool>(engine => engine.ProcessNextAsync());
    }

    /// <summary>Claims the next item as a worker does before it reads it; null when none can be claimed.</summary>
    internal Task<ScfdEngine.WorkClaim?> ClaimAsync()
    {
        return RunAsync<ScfdEngine, ScfdEngine.WorkClaim?>(engine => engine.ClaimAsync(ScfdEngine.ClaimPoolType.Shared, CancellationToken.None));
    }

    /// <summary>Reads a claimed item and reports its result, as the worker that holds the claim does.</summary>
    /// <param name="claim">The claim.</param>
    internal Task FinishAsync(ScfdEngine.WorkClaim claim)
    {
        return RunAsync<ScfdEngine, bool>(async engine =>
        {
            await engine.ExecuteAsync(claim, CancellationToken.None);

            return true;
        });
    }

    /// <summary>Works until nothing can be claimed.</summary>
    internal async Task DrainAsync()
    {
        for (int item = 0; item < 100; item++)
            if (!await WorkAsync())
                return;

        throw new InvalidOperationException("The queued work did not drain.");
    }

    /// <summary>Turns a stage of a section on with an interval, as the source console saves it.</summary>
    /// <param name="pipelineId">The section's pipeline.</param>
    /// <param name="type">The stage.</param>
    /// <param name="every">The interval.</param>
    internal async Task EnableStageAsync(
        Guid pipelineId,
        WorkType type,
        TimeSpan every)
    {
        var pipeline = await ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.GetPipelineAsync(pipelineId));
        var source = await ValueAsync<IRegistrationBroker, ContentSourceModel>(registry => registry.GetContentSourceAsync(pipeline.ContentSourceId));
        var stage = new ScheduleDeclaration
        {
            Type = type, ModeType = ScheduleModeType.Interval, Every = every, IsEnabled = true, Stage = new() { BatchSize = 10 },
        };
        await ValueAsync<PipelineStages, bool>(stages => stages.SaveAsync(pipeline, source, stage, seedOnly: false, CancellationToken.None));
    }

    /// <summary>Reads the stored posts, as the posts API does.</summary>
    internal Task<IReadOnlyList<PostModel>> PostsAsync()
    {
        return ValueAsync<IPostBroker, IReadOnlyList<PostModel>>(posts => posts.GetAllPostsAsync());
    }

    /// <summary>Pulls a subscription's events from its start, as a consumer does.</summary>
    /// <param name="subscriptionId">The subscription.</param>
    internal async Task<IReadOnlyList<DeliveryEvent>> EventsAsync(Guid subscriptionId)
    {
        return (await ValueAsync<IDeliveryBroker, CursorPage<DeliveryEvent>>(delivery => delivery.PullAsync(subscriptionId))).Data;
    }

    /// <summary>Reads every run as one line, oldest first: its type, end and counts.</summary>
    internal Task<string[]> RunsAsync()
    {
        return RunLinesAsync("true");
    }

    /// <summary>Reads the runs of one pipeline as <see cref="RunsAsync()"/> does.</summary>
    /// <param name="pipelineId">The pipeline.</param>
    internal Task<string[]> RunsAsync(Guid pipelineId)
    {
        return RunLinesAsync($"pipeline_id = '{pipelineId}'");
    }

    /// <summary>Runs a statement that writes, as an operator or an earlier setup left the store.</summary>
    /// <param name="sql">The statement.</param>
    internal async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Reads one value.</summary>
    /// <typeparam name="T">The value's type.</typeparam>
    /// <param name="sql">The query.</param>
    internal async Task<T> ScalarAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);

        return (T)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>Reads the ids of the stored sources no setup provisions.</summary>
    internal Task<Guid[]> UnrelatedSourceIdsAsync()
    {
        return ScalarAsync<Guid[]>(
            $"SELECT array_agg(id ORDER BY key) FROM scfd.content_sources WHERE content_publisher_key = '{UnrelatedPublisher}'");
    }

    /// <summary>Reads the unrelated publisher and source rows with their <c>xmin</c>, every column included.</summary>
    internal Task<string> UnrelatedRowsAsync()
    {
        return ScalarAsync<string>($"""
            SELECT string_agg(line, E'\n' ORDER BY line) FROM (
                SELECT t.xmin::text || t::text AS line FROM scfd.content_publishers t WHERE t.key = '{UnrelatedPublisher}'
                UNION ALL
                SELECT t.xmin::text || t::text FROM scfd.content_sources t WHERE t.content_publisher_key = '{UnrelatedPublisher}') AS stored
            """);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await Provider.DisposeAsync();
        if (_owned is not null)
            await _owned.DisposeAsync();
    }

    private async Task<string[]> RunLinesAsync(string filter)
    {
        return (await ScalarAsync<string>($"""
            SELECT coalesce(string_agg(concat_ws(' ', type, status, completion_reason_type, 'captured=' || captured,
                'unchanged=' || unchanged, 'failed=' || failed, 'requests=' || requests), E'\n' ORDER BY queued_at, type), '')
            FROM scfd.runs WHERE {filter}
            """)).Split('\n');
    }

    private static ContentSourceSpec UnrelatedSpec(string key, string url)
    {
        return new()
        {
            Key = new ContentSourceKey(key),
            ContentPublisherKey = new OrganizationKey(UnrelatedPublisher),
            Name = key,
            PlatformInstanceType = PlatformInstanceType.Other,
            Url = new Uri(url),
            ReadMethod = ContentSourceReadMethod.Page,
        };
    }
}
