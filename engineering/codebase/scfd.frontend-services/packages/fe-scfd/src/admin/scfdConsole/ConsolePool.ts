import { computed, shallowRef } from 'vue';
import type { ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import type {
  CatalogContentSourceModel,
  ContentPublisherModel,
  ContentSourceCapabilitiesModel,
  ContentSourceModel,
  ContentSourceOverviewModel,
  PipelineModel,
  RunModel,
  SubscriptionModel,
  TenantModel,
} from '../../contracts';
import type { ScfdClient } from '../../kit';
import { createLatestRead, createReadSlot, settle, stateAfterFailure, timed } from './ConsoleRead';
import { failureText } from './FailureText';
import { ReadState } from './ReadState';

/** The `document.visibilityState` of a page nobody sees. @internal */
const HiddenVisibility = 'hidden';

/** How often the pool refreshes unless the host says otherwise (milliseconds). @internal */
const DefaultRefreshMs = 5000;

/** Configures the pool's reads. @internal */
interface ConsolePoolOptions {
  /** Whether the session may read the source catalog, which only operators see. */
  readonly canReadCatalog: () => boolean;
  /** Called after each finished refresh, with why the workspace could not be read, if it could not. */
  readonly onRefreshed: (failure?: ApiFailure) => void;
  readonly refreshIntervalMs: number | undefined;
}

/** Orders runs newest first. @internal */
function newestFirst(a: RunModel, b: RunModel) {
  return (b.queuedAtUtc ?? '').localeCompare(a.queuedAtUtc ?? '');
}

/** Everything the console reads of the open workspace and keeps on screen, refreshed while the tab is visible. */
export function createConsolePool({ canReadCatalog, onRefreshed, refreshIntervalMs }: ConsolePoolOptions) {
  const tenants = createReadSlot<readonly TenantModel[]>([]);
  const sources = createReadSlot<readonly ContentSourceModel[]>([]);
  const pipelines = createReadSlot<readonly PipelineModel[]>([]);
  const overviews = createReadSlot<readonly ContentSourceOverviewModel[]>([]);
  const publishers = createReadSlot<readonly ContentPublisherModel[]>([]);
  const subscriptions = createReadSlot<readonly SubscriptionModel[]>([]);
  /** The instance's source catalog: every registered source and whether this instance turned it on. */
  const catalog = createReadSlot<readonly CatalogContentSourceModel[]>([]);
  const slots = [tenants, sources, pipelines, overviews, publishers, subscriptions, catalog];
  const runsByPipeline = shallowRef<Readonly<Record<string, readonly RunModel[]>>>({});
  const runStates = shallowRef<Readonly<Record<string, ReadState>>>({});
  const capabilities = shallowRef<Readonly<Record<string, ContentSourceCapabilitiesModel>>>({});
  const capabilityErrors = shallowRef<Readonly<Record<string, string>>>({});

  let api: ScfdClient | null = null;
  /** Cancels the retries under way once a newer refresh starts: their answers would be older than its own. */
  let retries = new AbortController();
  /** Cancels what the open connection reads outside a refresh. */
  let connection = new AbortController();
  let timer: ReturnType<typeof setInterval> | undefined;
  const requestedCapabilities = new Set<string>();

  /** Every loaded run of the pool, newest first. */
  const runs = computed(() =>
    Object.entries(runsByPipeline.value)
      .flatMap(([pipelineId, rows]) => rows.map((run) => (run.pipelineId ? run : { ...run, pipelineId })))
      .sort(newestFirst),
  );

  const poolRead = createLatestRead(async (signal) => {
    const open = api;
    if (!open) return;
    retries.abort();
    retries = new AbortController();
    const reading = timed(signal);
    // Runs are listed per pipeline, so they wait for the pipelines, and no slower list holds them.
    const registryRead = Promise.all([
      sources.land(signal, () => open.listContentSources(reading)),
      pipelines.land(signal, () => open.listPipelines(reading)),
    ]).then(async (results) => {
      if (signal.aborted) return results;
      void loadCapabilities();
      await loadRuns(signal);
      return results;
    });
    const [[sourceResult, pipelineResult], overviewResult] = await Promise.all([
      registryRead,
      overviews.land(signal, () => open.listContentSourceOverview(reading)),
      publishers.land(signal, () => open.listContentPublishers(reading)),
      subscriptions.land(signal, () => open.listSubscriptions(reading)),
      tenants.land(signal, () => open.listTenants(reading)),
    ]);
    if (signal.aborted) return;
    if (!overviewResult.ok && sourceResult.ok) keepSourceStatuses(sourceResult.value);
    const failed = [sourceResult, pipelineResult, overviewResult].find((result) => !result.ok);
    onRefreshed(failed?.failure);
    // The sidebar counts the available sources, so an operator's session reads the catalog once, outside the poll.
    if (catalog.state.value === ReadState.Loading) void catalogRead.join();
  });

  const catalogRead = createLatestRead(async (signal) => {
    const open = api;
    if (open && canReadCatalog()) await catalog.land(signal, () => open.listContentSourceCatalog(timed(signal)));
  });

  /** Keeps the overviews' source statuses as fresh as the source list when only the overview read failed. */
  function keepSourceStatuses(registry: readonly ContentSourceModel[]) {
    const statuses = new Map(registry.map((source) => [source.id, source.status]));
    overviews.data.value = overviews.data.value.map((overview) => {
      const status = statuses.get(overview.contentSourceId);
      return status !== undefined && overview.contentSourceStatus !== undefined
        ? { ...overview, contentSourceStatus: status }
        : overview;
    });
  }

  /** Loads every pipeline's runs, or only the named ones; a failed read keeps its last good rows. */
  async function loadRuns(signal: AbortSignal, onlyIds?: readonly string[]) {
    const open = api;
    if (!open) return;
    const ids = pipelines.data.value.map((item) => item.id).filter((id) => !onlyIds || onlyIds.includes(id));
    const reading = timed(signal);
    const results = await Promise.all(ids.map((id) => settle(() => open.listRuns(id, reading))));
    if (signal.aborted) return;
    const nextRuns = { ...runsByPipeline.value };
    const nextStates = { ...runStates.value };
    results.forEach((result, index) => {
      const id = ids[index]!;
      if (result.ok) nextRuns[id] = result.value;
      nextStates[id] = result.ok ? ReadState.Ready : stateAfterFailure(runStateOf(id));
    });
    const listed = new Set(pipelines.data.value.map((item) => item.id));
    runsByPipeline.value = Object.fromEntries(Object.entries(nextRuns).filter(([id]) => listed.has(id)));
    runStates.value = Object.fromEntries(Object.entries(nextStates).filter(([id]) => listed.has(id)));
  }

  function runStateOf(pipelineId: string): ReadState {
    return runStates.value[pipelineId] ?? ReadState.Loading;
  }

  /** Reads each source's adapter metadata once per connection; a failed read is asked again on the next refresh. */
  async function loadCapabilities(onlyContentSourceId?: string) {
    const open = api;
    if (!open) return;
    const { signal } = connection;
    const ids = new Set([
      ...sources.data.value.map((item) => item.id),
      ...pipelines.data.value.map((item) => item.contentSourceId),
    ]);
    await Promise.all(
      [...ids]
        .filter((id) => (!onlyContentSourceId || id === onlyContentSourceId) && !requestedCapabilities.has(id))
        .map(async (id) => {
          requestedCapabilities.add(id);
          const result = await settle(() => open.getContentSourceCapabilities(id, timed(signal)));
          if (signal.aborted) return;
          if (result.ok) capabilities.value = { ...capabilities.value, [id]: result.value };
          else requestedCapabilities.delete(id);
          capabilityErrors.value = { ...capabilityErrors.value, [id]: result.ok ? '' : failureText(result.failure) };
        }),
    );
  }

  function close() {
    api = null;
    clearInterval(timer);
    connection.abort();
    poolRead.cancel();
    catalogRead.cancel();
    requestedCapabilities.clear();
    for (const slot of slots) slot.reset();
    runsByPipeline.value = {};
    runStates.value = {};
    capabilities.value = {};
    capabilityErrors.value = {};
  }

  return {
    tenants,
    sources,
    pipelines,
    overviews,
    publishers,
    subscriptions,
    catalog,
    runs,
    runStateOf,
    capabilities,
    capabilityErrors,
    /** Starts reading with a connected client, from empty lists. */
    open(client: ScfdClient) {
      close();
      api = client;
      connection = new AbortController();
      timer = setInterval(() => {
        if (document.visibilityState !== HiddenVisibility && !poolRead.isReading) void poolRead.start();
      }, refreshIntervalMs ?? DefaultRefreshMs);
      void poolRead.start();
    },
    /** Stops reading and forgets what was read. */
    close,
    /** Reads the pool afresh; it resolves once what was on the server at the call, or later, is on screen. */
    refresh: () => poolRead.start(),
    /** Reads the catalog, or joins the read under way. */
    loadCatalog: () => catalogRead.join(),
    /** Reads the catalog afresh. */
    refreshCatalog: () => catalogRead.start(),
    /** Reads only the named pipelines' runs again, unless a newer refresh starts meanwhile. */
    retryRuns: (ids: readonly string[]) => loadRuns(AbortSignal.any([connection.signal, retries.signal]), ids),
    /** Reads a source's adapter metadata again, keeping the last good description. */
    retryCapabilities(contentSourceId: string) {
      requestedCapabilities.delete(contentSourceId);
      return loadCapabilities(contentSourceId);
    },
    /** Keeps the pipeline a write answered with, so the next edit builds on it even if the refresh fails. */
    keepPipeline(pipeline: PipelineModel) {
      const rows = pipelines.data.value;
      pipelines.data.value = rows.some((row) => row.id === pipeline.id)
        ? rows.map((row) => (row.id === pipeline.id ? pipeline : row))
        : [...rows, pipeline];
    },
  };
}
