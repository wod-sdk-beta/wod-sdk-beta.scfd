import { computed, shallowRef } from 'vue';
import type { ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { createPoller, PollerState } from '@wod-sdk-beta/fe/foundation/net';
import type { Result } from '@wod-sdk-beta/fe/foundation/results';
import {
  ContentSourceStatus,
  PipelineStatus,
  type CatalogContentSourceModel,
  type ContentPublisherDto,
  type ContentSourceCapabilitiesModel,
  type ContentSourceModel,
  type ContentSourceOverviewModel,
  type PipelineModel,
  type RunModel,
  type SubscriptionModel,
  type TenantModel,
} from '../../contracts';
import type { ScfdClient } from '../../kit';
import { HttpStatus } from '../../to-extract/foundation/http/HttpStatus';
import { createBundledRead } from './BundledRead';
import { moveConsoleClock } from './ConsoleClock';
import { createLatestRead, createReadSlot, settle, timed, type ReadSlot } from './ConsoleRead';
import { failureText } from './FailureText';
import { nextAutomaticSchedule } from './PipelineSchedule';
import { ReadState } from './ReadState';

/** The `document.visibilityState` of a page nobody sees. @internal */
const HiddenVisibility = 'hidden';

/** How often the pool refreshes without a live run feed, unless the host says otherwise (milliseconds). @internal */
const DefaultRefreshMs = 5000;

/** The shortest time between two reads for a time that passed (milliseconds). @internal */
const PassedDueGapMs = 30_000;

/** Configures the pool's reads. @internal */
interface ConsolePoolOptions {
  /** Whether the session may read the source catalog, which only operators see. */
  readonly canReadCatalog: () => boolean;
  /** Whether the session may read runs; the hub refuses one that may not. */
  readonly canReadRuns: () => boolean;
  /** Called after each finished refresh, with why the workspace could not be read, if it could not. */
  readonly onRefreshed: (failure?: ApiFailure) => void;
  readonly refreshIntervalMs: number | undefined;
}

/** Orders runs newest first. @internal */
function newestFirst(a: RunModel, b: RunModel) {
  return b.queuedAtUtc.localeCompare(a.queuedAtUtc);
}

/** Everything the console reads of the open workspace and keeps on screen: on a run's change, else on a timer. */
export function createConsolePool({ canReadCatalog, canReadRuns, onRefreshed, refreshIntervalMs }: ConsolePoolOptions) {
  const tenants = createReadSlot<readonly TenantModel[]>([]);
  const sources = createReadSlot<readonly ContentSourceModel[]>([]);
  const pipelines = createReadSlot<readonly PipelineModel[]>([]);
  const overviews = createReadSlot<readonly ContentSourceOverviewModel[]>([]);
  const publishers = createReadSlot<readonly ContentPublisherDto[]>([]);
  const subscriptions = createReadSlot<readonly SubscriptionModel[]>([]);
  /** The instance's source catalog: every registered source and whether this instance turned it on. */
  const catalog = createReadSlot<readonly CatalogContentSourceModel[]>([]);
  /** Every pipeline's newest runs, read in one request. */
  const runList = createReadSlot<readonly RunModel[]>([]);
  const refreshed = [tenants, sources, pipelines, overviews, publishers, subscriptions, runList];
  /** The lists the server forbids this caller, with its answer, until somebody asks for the pool again. */
  const forbidden = new Map<object, Result<never, ApiFailure>>();
  const capabilities = shallowRef<Readonly<Record<string, ContentSourceCapabilitiesModel>>>({});
  const capabilityErrors = shallowRef<Readonly<Record<string, string>>>({});

  let api: ScfdClient | null = null;
  /** Cancels the retries and change reads under way once a newer read starts: their answers would be older. */
  let retries = new AbortController();
  /** Cancels what the open connection reads outside a refresh. */
  let connection = new AbortController();
  /** Whether the run feed is connected and tells of changes, so nothing is asked on the timer. */
  let isLive = false;
  /** When the runs and the lists they move were last asked for (epoch milliseconds). */
  let askedAt = 0;
  let unsubscribe: (() => void) | undefined;
  const requestedCapabilities = new Set<string>();

  /** Reads a list into its slot; a forbidden one answers as before, so no timer asks for it again. */
  async function land<T>(slot: ReadSlot<T>, signal: AbortSignal, read: () => Promise<Result<T, ApiFailure>>) {
    const known = forbidden.get(slot);
    if (known) return known;
    const result = await slot.land(signal, read);
    if (!result.ok && result.failure.status === HttpStatus.Forbidden && !signal.aborted) forbidden.set(slot, result);
    return result;
  }

  /** Every loaded run of the pool, newest first. */
  const runs = computed(() => [...runList.data.value].sort(newestFirst));

  const poolRead = createLatestRead(async (signal) => {
    const open = api;
    if (!open) return;
    retries.abort();
    retries = new AbortController();
    changes.clear();
    const reading = timed(signal);
    const [failure] = await Promise.all([
      readRunLists(open, signal, reading),
      land(publishers, signal, () => open.listContentPublishers(reading)),
      land(subscriptions, signal, () => open.listSubscriptions(reading)),
      land(tenants, signal, () => open.listTenants(reading)),
    ]);
    if (signal.aborted) return;
    onRefreshed(failure);
    // The sidebar counts the available sources, so an operator's session reads the catalog once, outside the poll.
    if (catalog.state.value === ReadState.Loading) void catalogRead.join();
  });

  /** Reads again what a run's change moves, once for the changes that arrive together. */
  const changes = createBundledRead(async () => {
    const open = api;
    // A hidden tab asks nothing: it refreshes when it is seen again.
    if (!open || document.visibilityState === HiddenVisibility) return;
    const opened = connection.signal;
    // The refresh under way may have asked before the change.
    if (poolRead.isReading) await poolRead.join();
    if (opened.aborted) return;
    retries.abort();
    retries = new AbortController();
    const signal = AbortSignal.any([opened, retries.signal]);
    const failure = await readRunLists(open, signal, timed(signal));
    if (!signal.aborted) onRefreshed(failure);
  });

  /** Reads the runs and the lists they move; resolves to why the workspace could not be read, if it could not. */
  async function readRunLists(open: ScfdClient, signal: AbortSignal, reading: AbortSignal) {
    askedAt = Date.now();
    // Adapter metadata is asked per source, so it waits for the lists that name them, and no slower list holds it.
    const registryRead = Promise.all([
      land(sources, signal, () => open.listContentSources(reading)),
      land(pipelines, signal, () => open.listPipelines(reading)),
    ]).then((results) => {
      if (!signal.aborted) void loadCapabilities();
      return results;
    });
    const [[sourceResult, pipelineResult], overviewResult] = await Promise.all([
      registryRead,
      land(overviews, signal, () => open.listContentSourceOverview(reading)),
      land(runList, signal, () => open.listRuns([], reading)),
    ]);
    if (signal.aborted) return undefined;
    if (!overviewResult.ok && sourceResult.ok) keepSourceStatuses(sourceResult.value);
    return [sourceResult, pipelineResult, overviewResult].find((result) => !result.ok)?.failure;
  }

  const catalogRead = createLatestRead(async (signal) => {
    const open = api;
    if (open && canReadCatalog()) await catalog.land(signal, () => open.listContentSourceCatalog(timed(signal)));
  });

  /** Keeps the overviews' source statuses as fresh as the source list when only the overview read failed. */
  function keepSourceStatuses(registry: readonly ContentSourceModel[]) {
    const statuses = new Map(registry.map((source) => [source.id, source.status]));
    overviews.data.value = overviews.data.value.map((overview) => {
      const status = statuses.get(overview.contentSourceId);
      return status !== undefined ? { ...overview, contentSourceStatus: status } : overview;
    });
  }

  /** Reads every pipeline's runs again; a failed read keeps the last good rows. */
  async function retryRuns() {
    const open = api;
    if (!open) return;
    const signal = AbortSignal.any([connection.signal, retries.signal]);
    forbidden.delete(runList);
    await land(runList, signal, () => open.listRuns([], timed(signal)));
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

  /** Whether a list or a source's metadata failed its last read, so it is asked again without waiting for a change. */
  function hasFailedRead() {
    return refreshed.some((slot) => slot.isRetryable) || Object.values(capabilityErrors.value).some(Boolean);
  }

  /** Whether a schedule's time or a pause's end passed since the last read: neither starts a run to tell of it. */
  function hasPassedTime() {
    const now = Date.now();
    if (now - askedAt < PassedDueGapMs) return false;
    // No scheduler runs a source that is off, not loaded or out of service, so its passed time would stay passed.
    const served = overviews.data.value
      .filter((source) => source.isAvailable && source.contentSourceStatus === ContentSourceStatus.Active)
      .map((source) => source.contentSourceId);
    const active = pipelines.data.value.filter(
      (pipeline) => pipeline.status === PipelineStatus.Active && served.includes(pipeline.contentSourceId),
    );
    const next = nextAutomaticSchedule(active.flatMap((pipeline) => pipeline.schedules));
    const times = [next?.nextDueAtUtc, ...overviews.data.value.map(({ health }) => health.pausedUntil)];
    return times.some((time) => !!time && Date.parse(time) <= now);
  }

  /** The timer's turn: it asks only while no feed tells of changes, to heal a failed read, or once a time passed. */
  function poll() {
    moveConsoleClock();
    if (poolRead.isReading) return;
    if (!isLive || hasFailedRead()) void poolRead.start();
    else if (hasPassedTime()) changes.note();
  }

  /** Takes its turns while the tab is seen, one of them at once when it is seen again. */
  const poller = createPoller(poll, {
    intervalMs: refreshIntervalMs ?? DefaultRefreshMs,
    autoStart: false,
    // The browser's word on the network says nothing of a service on this machine.
    pauseWhenOffline: false,
    onStateChange: (state) => state === PollerState.Running && onSeen(),
  });

  /** Reads what the feed does not tell of, such as another operator's edits, when a followed tab is seen again. */
  function onSeen() {
    forbidden.clear();
    if (!isLive) return;
    // The refresh under way may have asked before a change that came while the tab was hidden.
    if (poolRead.isReading) changes.note();
    else void poolRead.start();
  }

  function follow(client: ScfdClient) {
    if (!client.runFeed || !canReadRuns()) return;
    unsubscribe = client.runFeed.subscribe({
      onRunChanged: changes.note,
      onResync: changes.note,
      onConnectionChanged(isConnected) {
        isLive = isConnected;
        // What changed before the connection opened was not told.
        if (isConnected) changes.note();
      },
    });
  }

  function close() {
    api = null;
    poller.stop();
    unsubscribe?.();
    unsubscribe = undefined;
    isLive = false;
    changes.clear();
    connection.abort();
    poolRead.cancel();
    catalogRead.cancel();
    requestedCapabilities.clear();
    forbidden.clear();
    for (const slot of [...refreshed, catalog]) slot.reset();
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
    runsState: runList.state,
    capabilities,
    capabilityErrors,
    /** Starts reading with a connected client, from empty lists. */
    open(client: ScfdClient) {
      close();
      api = client;
      connection = new AbortController();
      poller.start();
      follow(client);
      void poolRead.start();
    },
    /** Stops reading and forgets what was read. */
    close,
    /** Reads the pool afresh; it resolves once what was on the server at the call, or later, is on screen. */
    refresh() {
      forbidden.clear();
      return poolRead.start();
    },
    /** Reads the catalog, or joins the read under way. */
    loadCatalog: () => catalogRead.join(),
    /** Reads the catalog afresh. */
    refreshCatalog: () => catalogRead.start(),
    /** Reads every pipeline's runs again, unless a newer refresh starts meanwhile. */
    retryRuns,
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

export type ConsolePool = ReturnType<typeof createConsolePool>;
