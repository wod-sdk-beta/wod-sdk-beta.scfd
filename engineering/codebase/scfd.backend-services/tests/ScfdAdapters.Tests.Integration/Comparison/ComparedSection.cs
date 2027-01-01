using System.Text.Json;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ScfdAdapters.Tests.Integration.Setup;
using WoD.Sdk.Beta.Be.Foundation.Serialization;
using WoD.Sdk.Beta.Be.Scfd.Collection.DependencyInjection;
using WoD.Sdk.Beta.Be.Scfd.Collection.Fetching;
using WoD.Sdk.Beta.Be.Scfd.Module.Engine;
using WoD.Sdk.Beta.Be.Scfd.Pipelines;
using WoD.Sdk.Beta.Be.Scfd.Registration;
using WoD.Sdk.Beta.Be.Scfd.Runs;
using WoD.Sdk.Beta.Be.Scfd.Sources;
using WoD.Sdk.Beta.Be.Scfd.Steps;

namespace ScfdAdapters.Tests.Integration.Comparison;

/// <summary>Represents one section worked by the real engine, fetch and store over a recorded origin.</summary>
/// <remarks>Its enumerate and detail steps run the engine's own broker or the source's typed one.</remarks>
internal sealed class ComparedSection : IAsyncDisposable
{
    private static readonly TimeSpan PreviewEvery = TimeSpan.FromHours(1), FollowUpEvery = TimeSpan.FromMinutes(1);

    private readonly List<(StepItem Item, StepResult Result)> _steps = [];
    private readonly List<FetchRequest> _fetches = [];

    private ComparedSection(RecordedOrigin origin)
    {
        Origin = origin;
    }

    /// <summary>Gets the host.</summary>
    internal SetupHost Host { get; private set; } = null!;

    /// <summary>Gets the origin the host fetches from.</summary>
    internal RecordedOrigin Origin { get; }

    /// <summary>Gets the section's pipeline.</summary>
    internal Guid PipelineId { get; private set; }

    /// <summary>Gets what each step returned to the engine, in order.</summary>
    internal IReadOnlyList<(StepItem Item, StepResult Result)> Steps => _steps;

    /// <summary>Gets what each step asked the fetch for, in order.</summary>
    internal IReadOnlyList<FetchRequest> Fetches => _fetches;

    /// <summary>Plays one scenario with the engine's broker and with the typed one, each over an origin of its own.</summary>
    /// <typeparam name="T">What the scenario leaves.</typeparam>
    /// <param name="pair">The source and its two brokers.</param>
    /// <param name="createOrigin">Builds an origin.</param>
    /// <param name="play">The scenario.</param>
    internal static async Task<(T Engine, T Typed)> PlayAsync<T>(
        BrokerPair pair,
        Func<RecordedOrigin> createOrigin,
        Func<ComparedSection, Task<T>> play)
    {
        async Task<T> PlayOneAsync(bool isTyped)
        {
            await using var section = await StartAsync(pair, isTyped, createOrigin());

            return await play(section);
        }

        T[] left = await Task.WhenAll(PlayOneAsync(isTyped: false), PlayOneAsync(isTyped: true));

        return (left[0], left[1]);
    }

    /// <summary>Boots a host over an origin of its own; its worker loop stays off, a test works its queue.</summary>
    /// <param name="pair">The source and its two brokers.</param>
    /// <param name="isTyped">Whether the typed broker takes the enumerate and detail steps over.</param>
    /// <param name="origin">The origin.</param>
    internal static async Task<ComparedSection> StartAsync(
        BrokerPair pair,
        bool isTyped,
        RecordedOrigin origin)
    {
        var section = new ComparedSection(origin);
        section.Host = await SetupHost.StartAsync(new SkippingClock(), services =>
        {
            services.Configure<ScfdEngineOptions>(options => options.Enabled = false);
            services.Replace(ServiceDescriptor.Singleton<IFetchTransportFactory>(origin));
            pair.AddToEngine(services);
            if (isTyped)
                pair.AddBroker(services.AddSourceCollection());
            section.Record(services, pair, isTyped);
        });
        var pipelines = await section.Host.ValueAsync<IRegistrationBroker, IReadOnlyList<PipelineModel>>(registry => registry.GetAllPipelinesAsync());
        section.PipelineId = pipelines.Single(pipeline => pipeline.TargetKey == pair.TargetKey).Id;

        return section;
    }

    /// <summary>Works the listing's preview and then the follow-up of what it lists, as the schedules queue them.</summary>
    internal async Task CollectAsync()
    {
        await PreviewAsync();
        await QueueFollowUpAsync();
        await Host.DrainAsync();
    }

    /// <summary>Turns the section's two schedules on and works the preview that is then due.</summary>
    internal async Task PreviewAsync()
    {
        await Host.EnableStageAsync(PipelineId, WorkType.PostPreviewCapture, PreviewEvery);
        await Host.EnableStageAsync(PipelineId, WorkType.PostFollowUpCapture, FollowUpEvery);
        (await Host.TickAsync()).Should().Be(1, "the preview is due and the follow-up has nothing to read");
        await Host.DrainAsync();
    }

    /// <summary>Moves to the follow-up's next slot and queues it, without working it.</summary>
    internal async Task QueueFollowUpAsync()
    {
        Host.Clock.Advance(FollowUpEvery);
        (await Host.TickAsync()).Should().Be(1, "listed items are due");
    }

    /// <summary>Saves the preview stage with an operator's settings.</summary>
    /// <param name="stage">The settings.</param>
    internal async Task SavePreviewAsync(PipelineStageOptions stage)
    {
        var pipeline = await Host.ValueAsync<IRegistrationBroker, PipelineModel>(registry => registry.GetPipelineAsync(PipelineId));
        var source = await Host.ValueAsync<IRegistrationBroker, ContentSourceModel>(registry => registry.GetContentSourceAsync(pipeline.ContentSourceId));
        var schedule = new ScheduleDeclaration
        {
            Type = WorkType.PostPreviewCapture, ModeType = ScheduleModeType.Interval, Every = PreviewEvery, IsEnabled = true, Stage = stage,
        };
        await Host.ValueAsync<PipelineStages, bool>(stages => stages.SaveAsync(pipeline, source, schedule, seedOnly: false, CancellationToken.None));
    }

    /// <summary>Starts a run of the section by hand and works it.</summary>
    /// <param name="type">The kind of work.</param>
    internal async Task RunAsync(WorkType type)
    {
        await Host.ValueAsync<IRunBroker, RunModel>(runs => runs.StartAsync(PipelineId, type));
        await Host.DrainAsync();
    }

    /// <summary>Reads what the section left in the store and at the origin.</summary>
    internal async Task<SectionReadings> ReadAsync()
    {
        return new()
        {
            Requests = [.. Origin.Requests],
            Returned = [.. _steps.SelectMany(step => step.Result.Captures).Select(SectionReadings.Text).Order(StringComparer.Ordinal)],
            Captures = await LinesAsync("""
                SELECT concat_ws(' ', l.external_key, l.url, l.origin_key, c.request_url, c.final_url, c.http_status, c.body_bytes,
                    encode(c.raw_hash, 'hex'), encode(sha256(c.body_inline), 'hex'), encode(c.content_hash, 'hex'), c.warnings) AS line
                FROM scfd.captures c JOIN scfd.post_links l ON l.id = c.link_id
                """),
            Revisions = await LinesAsync("""
                SELECT concat_ws(' ', l.external_key, l.status, r.revision, encode(r.content_hash, 'hex'), r.updated_fields) AS line
                FROM scfd.post_revisions r JOIN scfd.post_links l ON l.post_id = r.post_id
                """),
            Fields = [.. (await Host.PostsAsync()).Select(post => (post.Links[0].ExternalKey, Json: JsonSerializer.Serialize(post.Base, JsonOptionsConstants.Default)))
                .OrderBy(post => post.ExternalKey, StringComparer.Ordinal).Select(post => post.ExternalKey + " " + post.Json)],
            Listed = await LinesAsync("""
                SELECT concat_ws(' ', external_key, url, title, published_at, native_fields, 'revision', revision, detail_state, detail_attempts) AS line
                FROM scfd.discoveries
                """),
            Pages = await LinesAsync("""
                SELECT concat_ws(' ', target, payload, 'from', entry_url, CASE WHEN completed_at IS NULL THEN 'open' ELSE 'read' END) AS line
                FROM scfd.catalog_pages
                """),
            Attempts = await LinesAsync("""
                SELECT concat_ws(' ', w.step, w.target, w.state, 'attempt', a.attempt, a.outcome, a.observed_category_path, a.message,
                    'retry in ' || round(extract(epoch FROM a.retry_at - a.finished_at)) || ' s') AS line
                FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id = a.work_item_id
                """),
            Traces = await LinesAsync("""
                SELECT concat_ws(' ', w.step, w.target, coalesce(a.http_status::text, 'no status'), 'operations',
                    (SELECT string_agg(operation->>'key', ',') FROM jsonb_array_elements(a.operations) operation)) AS line
                FROM scfd.step_attempts a JOIN scfd.work_item w ON w.id = a.work_item_id
                """),
            Runs = await Host.RunsAsync(),
        };
    }

    /// <summary>Reads the lines of a query that names its one column <c>line</c>, sorted.</summary>
    /// <param name="sql">The query.</param>
    internal async Task<string[]> LinesAsync(string sql)
    {
        return (await Host.ScalarAsync<string>($"SELECT coalesce(string_agg(line, chr(10) ORDER BY line), '') FROM ({sql}) AS stored"))
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        return Host.DisposeAsync();
    }

    /// <summary>Puts the typed broker in its place, and keeps what every step returns and asks the fetch for.</summary>
    private void Record(
        IServiceCollection services,
        BrokerPair pair,
        bool isTyped)
    {
        ServiceDescriptor[] held = [.. services.Where(item => item.ServiceType == typeof(IStepBroker))];
        services.RemoveAll<IStepBroker>();
        foreach (var item in held)
            services.AddScoped<IStepBroker>(provider =>
            {
                var broker = (IStepBroker)item.ImplementationFactory!(provider);
                bool isReplaced = isTyped && broker.AdapterKey == pair.AdapterKey && broker.StepKey is "enumerate" or "detail";

                return new RecordingStepBroker(isReplaced ? new CollectionStepBroker(broker.AdapterKey, broker.StepKey, pair.Broker(provider)) : broker, _steps);
            });
        var fetcher = services.Single(item => item.ServiceType == typeof(IPageFetcher));
        services.Replace(ServiceDescriptor.Singleton<IPageFetcher>(provider =>
            new RecordingPageFetcher((IPageFetcher)ActivatorUtilities.CreateInstance(provider, fetcher.ImplementationType!), _fetches)));
    }

    private sealed class RecordingStepBroker(IStepBroker inner, List<(StepItem, StepResult)> steps) : IStepBroker
    {
        /// <inheritdoc />
        public string AdapterKey => inner.AdapterKey;

        /// <inheritdoc />
        public string StepKey => inner.StepKey;

        /// <inheritdoc />
        public IReadOnlyList<string> OperationKeys => inner.OperationKeys;

        /// <inheritdoc />
        public bool ShouldResumeAfterRateLimit => inner.ShouldResumeAfterRateLimit;

        /// <inheritdoc />
        public async Task<StepResult> ExecuteAsync(
            StepItem item,
            IStepContext context,
            CancellationToken cancellationToken = default)
        {
            var result = await inner.ExecuteAsync(item, context, cancellationToken);
            steps.Add((item, result));

            return result;
        }
    }

    private sealed class RecordingPageFetcher(IPageFetcher inner, List<FetchRequest> fetches) : IPageFetcher
    {
        /// <inheritdoc />
        public Task<FetchResponse> FetchAsync(FetchRequest request, CancellationToken cancellationToken = default)
        {
            fetches.Add(request);

            return inner.FetchAsync(request, cancellationToken);
        }
    }
}
