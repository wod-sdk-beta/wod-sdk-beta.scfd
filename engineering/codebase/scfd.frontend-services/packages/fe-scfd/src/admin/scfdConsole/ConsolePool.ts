import { computed, shallowRef } from 'vue';
import type { ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { createPoller, PollerState } from '@wod-sdk-beta/fe/foundation/net';
import { ResultExtensions, type Result } from '@wod-sdk-beta/fe/foundation/results';
import {
  ContentSourceStatus,
  PipelineStatus,
  type CatalogContentSourceModel,
  type ContentPublisherDto,
  type ContentSourceCapabilitiesModel,
  type ContentSourceModel,
  type ContentSourceOverviewModel,
  type PipelineModel,
  type RunChangedMessage,
  type RunModel,
  type SubscriptionModel,
  type TenantModel,
} from '../../contracts';
import type { ScfdClient } from '../../kit';
import { HttpStatus } from '../../to-extract/foundation/http/HttpStatus';
import { createBundledRead } from './BundledRead';
import { consoleNow, moveConsoleClock } from './ConsoleClock';
import { createLatestRead, createReadSlot, settle, timed, type ReadSlot } from './ConsoleRead';
import { failureText } from './FailureText';
import { nextAutomaticSchedule } from './PipelineSchedule';
import { ReadState } from './ReadState';

/** The `document.visibilityState` of a page nobody sees. @internal */
const HiddenVisibility = 'hidden';

/** How often the pool refreshes without a live run feed, unless the host says otherwise (milliseconds). @internal */
const DefaultRefreshMs = 5000;

/** The shortest time between two reads for the changes of runs (milliseconds). @internal */
const ChangeGapMs = 3000;

/** The shortest time between two reads for a time that passed (milliseconds). @internal */
const PassedDueGapMs = 30_000;

/** The least step of the device's clock taken for a clock that was set (milliseconds). @internal */
const ClockStepMs = 30_000;

/** The moment `performance.now()` counts from by the device's clock: it stands still until that clock is set. @internal */
const clockStart = () => Date.now() - performance.now();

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

/** Hears that a run changed; without an id changes were missed, so any run may have. */
export type RunListener = (runId?: string) => void;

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
  /** The source list the connect check read; the first refresh takes it instead of asking for it again. */
  let checkedSources: readonly ContentSourceModel[] | undefined;
  /** Cancels the retries and change reads under way once a newer read starts: their answers would be older. */
  let retries = new AbortController();
  /** Cancels what the open connection reads outside a refresh. */
  let connection = new AbortController();
  /** Whether the run feed is connected and tells of changes, so nothing is asked on the timer. */
  const isFeedLive = shallowRef(false);
  /** Hear each change of a run as the feed tells it. */
  const runListeners = new Set<RunListener>();
  /** Whether the sources and pipelines on screen may be old: a change may have moved them, or their read failed. */
  let isRegistryOld = false;
  /** When the sources, the pipelines and their runs were last asked for together (`performance.now()`). */
  let askedAt = 0;
  /** The device's clock as the timer last found it. */
  let knownClockStart = clockStart();
  let unsubscribe: (() => void) | undefined;
  /** The parts of the page that show a source's adapter metadata. */
  const capabilityViews = new Set<{ readonly contentSourceId: string }>();
  /** The sources whose metadata was read, or is being read, over this connection. */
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
      readRunLists(open, signal, reading, true),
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
    const failure = await readRunLists(open, signal, timed(signal), isRegistryOld);
    if (!signal.aborted) onRefreshed(failure);
  }, ChangeGapMs);

  /** Reads the sources and the pipelines, the lists a run's counters never move. */
  async function readRegistry(open: ScfdClient, signal: AbortSignal, reading: AbortSignal) {
    askedAt = performance.now();
    isRegistryOld = false;
    const checked = checkedSources;
    checkedSources = undefined;
    const results = await Promise.all([
      land(sources, signal, async () => (checked ? ResultExtensions.ok(checked) : open.listContentSources(reading))),
      land(pipelines, signal, () => open.listPipelines(reading)),
    ]);
    if (!signal.aborted && results.some((result) => !result.ok)) isRegistryOld = true;
    return results;
  }

  /** Reads the runs and the lists they move; resolves to why the workspace could not be read, if it could not. */
  async function readRunLists(open: ScfdClient, signal: AbortSignal, reading: AbortSignal, withRegistry: boolean) {
    loadCapabilities();
    const [registry, overviewResult] = await Promise.all([
      withRegistry ? readRegistry(open, signal, reading) : undefined,
      land(overviews, signal, () => open.listContentSourceOverview(reading)),
      land(runList, signal, () => open.listRuns([], reading)),
    ]);
    if (signal.aborted) return undefined;
    const sourceResult = registry?.[0];
    if (!overviewResult.ok && sourceResult?.ok) keepSourceStatuses(sourceResult.value);
    return [...(registry ?? []), overviewResult].find((result) => !result.ok)?.failure;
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

  /** Reads the subscriptions alone: no run tells that a subscriber read on. */
  async function readSubscriptions() {
    const open = api;
    if (!open) return;
    const signal = AbortSignal.any([connection.signal, retries.signal]);
    await land(subscriptions, signal, () => open.listSubscriptions(timed(signal)));
  }

  /** Reads a source's adapter metadata; a failed read keeps the last good one, and the next refresh asks again. */
  async function readCapabilities(contentSourceId: string) {
    const open = api;
    if (!open) return;
    const { signal } = connection;
    requestedCapabilities.add(contentSourceId);
    const result = await settle(() => open.getContentSourceCapabilities(contentSourceId, timed(signal)));
    if (signal.aborted) return;
    if (result.ok) capabilities.value = { ...capabilities.value, [contentSourceId]: result.value };
    else requestedCapabilities.delete(contentSourceId);
    const error = result.ok ? '' : failureText(result.failure);
    capabilityErrors.value = { ...capabilityErrors.value, [contentSourceId]: error };
  }

  /** Reads the adapter metadata the page shows and this connection has not asked for yet. */
  function loadCapabilities() {
    for (const { contentSourceId } of capabilityViews)
      if (!requestedCapabilities.has(contentSourceId)) void readCapabilities(contentSourceId);
  }

  /** Whether a list or metadata on the page failed its last read, so it is asked again without waiting for a change. */
  function hasFailedRead() {
    return (
      refreshed.some((slot) => slot.isRetryable) ||
      [...capabilityViews].some(({ contentSourceId }) => capabilityErrors.value[contentSourceId])
    );
  }

  /** Whether a schedule's time or a pause's end passed since the last read: neither starts a run to tell of it. */
  function hasPassedTime() {
    if (performance.now() - askedAt < PassedDueGapMs) return false;
    const now = consoleNow().getTime();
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

  /** Whether the device's clock was set since the last turn; only an answer tells how far it is off the server's now. */
  function isClockSet() {
    const start = clockStart();
    if (Math.abs(start - knownClockStart) <= ClockStepMs) return false;
    knownClockStart = start;
    return true;
  }

  /** The timer's turn: it asks while no feed tells of changes, after a failed read or a set clock, or a passed time. */
  function poll() {
    moveConsoleClock();
    if (poolRead.isReading) return;
    if (!isFeedLive.value || hasFailedRead() || isClockSet()) void poolRead.start();
    else if (hasPassedTime()) noteMove();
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
    if (!isFeedLive.value) return;
    // The refresh under way may have asked before a change that came while the tab was hidden.
    if (poolRead.isReading) noteMove();
    else void poolRead.start();
  }

  /** Asks for every list a run moves: the change was more than a run's counters, or nobody can say what it was. */
  function noteMove() {
    isRegistryOld = true;
    changes.note();
  }

  function onRunChanged({ runId, status }: RunChangedMessage) {
    const shown = runList.data.value.find((run) => run.id === runId);
    if (shown?.status === status) changes.note();
    else noteMove();
    for (const listener of runListeners) listener(runId);
  }

  /** Asks again after a time without the feed's word. */
  function onChangesMissed() {
    noteMove();
    for (const listener of runListeners) listener();
  }

  function follow(client: ScfdClient) {
    if (!client.runFeed || !canReadRuns()) return;
    unsubscribe = client.runFeed.subscribe({
      onRunChanged,
      onResync: onChangesMissed,
      onConnectionChanged(isConnected) {
        isFeedLive.value = isConnected;
        // What changed before the connection opened was not told.
        if (isConnected) onChangesMissed();
      },
    });
  }

  function close() {
    api = null;
    poller.stop();
    unsubscribe?.();
    unsubscribe = undefined;
    isFeedLive.value = false;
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
    isFeedLive,
    /** Starts reading with a connected client from empty lists, its sources as the connect check read them. */
    open(client: ScfdClient, readSources: readonly ContentSourceModel[]) {
      close();
      api = client;
      checkedSources = readSources;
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
    /** Reads everything on screen afresh, the adapters' metadata and an opened catalog too. */
    readAgain() {
      if (!api) return;
      requestedCapabilities.clear();
      forbidden.clear();
      if (catalog.state.value !== ReadState.Loading) void catalogRead.start();
      void poolRead.start();
    },
    /** Reads the catalog, or joins the read under way. */
    loadCatalog: () => catalogRead.join(),
    /** Reads the catalog afresh. */
    refreshCatalog: () => catalogRead.start(),
    /** Reads every pipeline's runs again, unless a newer refresh starts meanwhile. */
    retryRuns,
    readSubscriptions,
    /** Reads a source's adapter metadata for a part of the page that shows it, until the returned function is called. */
    openCapabilities(contentSourceId: string) {
      const view = { contentSourceId };
      capabilityViews.add(view);
      loadCapabilities();
      return () => void capabilityViews.delete(view);
    },
    /** Reads a source's adapter metadata again, keeping the last good description. */
    retryCapabilities: readCapabilities,
    /** Tells the listener of each run's change as the feed names it, until the returned function is called. */
    onRunChanged(listener: RunListener) {
      runListeners.add(listener);
      return () => void runListeners.delete(listener);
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
