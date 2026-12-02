import {
  computed,
  inject,
  onMounted,
  onScopeDispose,
  provide,
  ref,
  shallowRef,
  watch,
  type ComputedRef,
  type InjectionKey,
  type Ref,
  type ShallowRef,
} from 'vue';
import { NoticeTone, type FeedbackBus } from '@wow-two-beta/fe/feedback';
import { ApiFailureFactory, type ApiFailure } from '@wow-two-beta/fe/foundation/http';
import { ResultExtensions, type Result } from '@wow-two-beta/fe/foundation/results';
import {
  type CatalogSourceModel,
  type ContainerModel,
  type CursorPage,
  type DeliveryEvent,
  type SubjectCalendarQuery,
  type SubjectPostsQuery,
  type SubjectSearchQuery,
  type PipelineModel,
  type PipelineUpdate,
  type PostModel,
  type PostRevisionModel,
  type PostProcessingModel,
  type RunModel,
  type ScheduleModel,
  type SourceCapabilitiesModel,
  type SourceGroupModel,
  type SourceModel,
  type SourceOverviewModel,
  type SourcePostModel,
  type SourcePostQuery,
  type SourceProcessedPostDetailsModel,
  type SourceProcessedQuery,
  type SourceUpdate,
  type SubscriptionModel,
  type TenantModel,
  RunStatus,
  ContainerKind,
  ScheduleMode,
  CatalogSourceState,
  PipelineState,
  SourceState,
  WorkKind,
  SourceReadiness,
} from '../../contracts';
import type { PipelineStageKind } from '../../contracts/PipelineStagesModel';
import { createScfdClient, type ScfdClient } from '../../kit';
import { failureText } from './FailureText';
import { sameSection, sourceSections, type SourceSection } from './SourceSections';
import { sourcePauseReason } from './SourcePresentation';
import { runProblem } from './SourceWords';
import { SourceTab } from './SourceTab';
import { PipelineTab } from './PipelineTab';
import { ReadState } from './ReadState';
import { CheckChoice } from './CheckChoice';
import { PlaceKind } from './PlaceKind';
import { HttpStatus } from './HttpStatus';

/** The failure code of a request the caller cancelled. @internal */
const CancelledCode = 'cancelled';

/** The `document.visibilityState` of a page nobody sees. @internal */
const HiddenVisibility = 'hidden';

/** The most posts a source panel reads at once (posts). @internal */
const SourcePostsLimit = 200;

/** The slashes at either end of a path. @internal */
const EdgeSlashes = /^\/+|\/+$/g;

export type { PipelineTab, SourceTab };

/** How an action reports its outcome. */
export interface ActionOptions {
  /** No success or failure notice: the caller shows the outcome inline. */
  readonly quiet?: boolean;
}

/** Names a place in the console, so a panel can link to it without knowing the host app's routes. */
export type ConsolePlace =
  | { readonly kind: typeof PlaceKind.Home }
  | { readonly kind: typeof PlaceKind.Sources; readonly group?: string }
  /** The registered sources this instance has not turned on, for operators. */
  | { readonly kind: typeof PlaceKind.Available }
  | {
      readonly kind: typeof PlaceKind.Source;
      readonly id: string;
      readonly tab?: SourceTab;
      readonly post?: string;
      /** A processed post's page: what the AI passes made of the post; `post` opens the captured post itself. */
      readonly processed?: string;
      readonly run?: string;
      /** The Runs tab narrowed to one UTC day, `YYYY-MM-DD` (`?day=`); other tabs ignore it. */
      readonly day?: string;
    }
  | { readonly kind: typeof PlaceKind.Pipelines }
  | {
      readonly kind: typeof PlaceKind.Pipeline;
      readonly id: string;
      readonly stage?: PipelineStageKind;
      readonly tab?: PipelineTab;
      readonly run?: string;
    }
  | { readonly kind: typeof PlaceKind.Subjects }
  | { readonly kind: typeof PlaceKind.Subject; readonly id: string }
  | { readonly kind: typeof PlaceKind.Subscribers; readonly section?: string }
  | { readonly kind: typeof PlaceKind.Access };

/** How often a section is checked for changes. */
export type SectionCheck = CheckChoice;

/** A change to one section's collecting: how often, how often it is checked, and its page limit. */
export interface SectionScheduleChange {
  /** Collect every this many hours. */
  readonly everyHours?: number;
  readonly check?: SectionCheck;
  /** Stop after this many pages, 1 to 20. */
  readonly maxPages?: number;
}

/** A post opened in full: its facts and its revisions, newest first. */
export interface PostDetails {
  readonly post: PostModel;
  readonly revisions: readonly PostRevisionModel[];
}

/** Lets panels link to places: the host app resolves each place to its own route. */
export interface ConsoleNavigation {
  /** The place's address, for the link's `href`. */
  href(place: ConsolePlace): string;
  /** Opens the place in the app, without reloading the page. */
  go(place: ConsolePlace): void;
}

/** Configures one console session. Pass a reactive object, such as a component's props, to keep the fields live. */
export interface ScfdConsoleOptions {
  /** The connected client; without one the console waits for an API key or a sign-in. */
  readonly client?: ScfdClient;
  /** The embedding app owns the connection: the console offers no key form and no disconnect. */
  readonly connectionManaged?: boolean;
  /** Where an opted-in local tab keeps its key between reloads. */
  readonly connectionStorage?: Storage;
  /** The signed-in scopes; omitted, every action shows and the server decides. */
  readonly permissions?: readonly string[];
  /** Whether the signed-in account operates SCFD; a tenant writes only to its private container. */
  readonly isOperator?: boolean;
  /** Whether this server runs a capture worker; `false` explains why queued runs wait. */
  readonly localWorkerEnabled?: boolean;
  /** Resolves and opens places; omitted, panels show names without links. */
  readonly navigation?: ConsoleNavigation;
  /** Sends action and refresh notices to the host's feedback bus. */
  readonly feedback?: FeedbackBus;
  /** How often the open container refreshes while the tab is visible. Default 5 seconds. */
  readonly refreshIntervalMs?: number;
}

/** The new pipeline a source and one of its sections describe. */
export interface PipelineDraft {
  readonly sourceId: string;
  readonly name?: string;
  /** The chosen section's URL; omitted, the pipeline follows the whole source. */
  readonly sectionUrl?: string;
  readonly restrictToPath?: boolean;
  readonly everyMinutes: number;
  readonly scheduleEnabled: boolean;
}

/** The subscription a tenant takes on a pipeline. */
export interface SubscriptionDraft {
  readonly tenantId: string;
  readonly pipelineId: string;
  readonly tag?: string;
}

/** Keeps a previously loaded snapshot visible when its refresh fails. @internal */
function failedState(previous: ReadState): ReadState {
  return previous === ReadState.Ready || previous === ReadState.Stale ? ReadState.Stale : ReadState.Unavailable;
}

/** The time zone a new schedule keeps when the console creates it. @internal */
const DefaultTimeZone = 'Asia/Tashkent';
/** A section turned on collects every six hours until an operator changes it. @internal */
const DefaultCaptureEvery = 'PT6H';
/** The intervals a check for changes runs at. @internal */
const CheckEvery: Record<Exclude<SectionCheck, 'off'>, string> = { daily: 'P1D', weekly: 'P7D' };

const ConnectionKey = 'scfd.console.connection';
const DefaultRefreshMs = 5000;
/** A watched run the loaded runs lack this long is forgotten. @internal */
const WatchMissingMs = 10 * 60_000;
/** How long a refresh read may take before it fails as timed out, so one hung read cannot stall every refresh. @internal */
const ReadTimeoutMs = 15_000;

/** Presents access failures without losing the server's actionable message. @internal */
function message(error: ApiFailure) {
  return error.status === HttpStatus.Unauthorized ? 'Sign in or reconnect to continue.' : failureText(error);
}

/** The signal a refresh read takes: cancelled with `signal`, or timed out after `ReadTimeoutMs`. @internal */
function timed(signal: AbortSignal) {
  return AbortSignal.any([signal, AbortSignal.timeout(ReadTimeoutMs)]);
}

/** The failure a read gets with no connection. @internal */
function offline() {
  return ApiFailureFactory.create('transport');
}

/** Orders runs newest first. @internal */
function newestFirst(a: RunModel, b: RunModel) {
  return (b.queuedAtUtc ?? '').localeCompare(a.queuedAtUtc ?? '');
}

/**
 * Creates the console's shared session: the connection, the open container and its data, refreshed on an interval,
 * and every mutation the panels run. Call it from a component's setup; `ScfdConsoleProvider` does.
 */
export function createScfdConsole(options: ScfdConsoleOptions) {
  const client = shallowRef<ScfdClient | null>(options.client ?? null);
  const canReadPostProcessing = computed(() => typeof client.value?.listPostProcessing === 'function');
  /** Whether the client reads a source's processed posts; an older client hides the Processed tab. */
  const canReadProcessed = computed(() => typeof client.value?.querySourceProcessed === 'function');
  /** What the open page names its last crumb, such as a processed post's title; the host's trail reads it. */
  const pageTitle = shallowRef<string>();
  /** Whether the client reads subjects; an older client hides the Subjects page. */
  const canReadSubjects = computed(() => client.value?.subjects !== undefined);
  const connecting = ref(client.value !== null);
  /** Whether the last connect failed for a reason other than access, keeping the client so `retryConnect` can retry. */
  const connectFailed = ref(false);
  const connected = computed(() => client.value !== null && !connecting.value && !connectFailed.value);
  const pending = ref(false);
  const failure = ref<string | null>(null);
  const notice = ref<string | null>(null);
  const containers = shallowRef<readonly ContainerModel[]>([]);
  const tenants = shallowRef<readonly TenantModel[]>([]);
  const containerId = ref('');
  const focusedPipelineId = ref('');
  /** True once the open container's first refresh finished. */
  const loaded = ref(false);
  const sources = shallowRef<readonly SourceModel[]>([]);
  const sourceListState = ref<ReadState>(ReadState.Loading);
  const pipelines = shallowRef<readonly PipelineModel[]>([]);
  const runsByPipeline = shallowRef<Readonly<Record<string, readonly RunModel[]>>>({});
  const runStates = shallowRef<Readonly<Record<string, ReadState>>>({});
  const overviews = shallowRef<readonly SourceOverviewModel[]>([]);
  const overviewState = ref<ReadState>(ReadState.Loading);
  const groups = shallowRef<readonly SourceGroupModel[]>([]);
  /** The instance's source catalog: every registered source and whether this instance turned it on. */
  const catalog = shallowRef<readonly CatalogSourceModel[]>([]);
  const catalogState = ref<ReadState>(ReadState.Loading);
  const subscriptions = shallowRef<readonly SubscriptionModel[]>([]);
  /** The subscriptions read: `unavailable` or `stale` after a failed read, which `retrySubscriptions` answers. */
  const subscriptionState = ref<ReadState>(ReadState.Loading);
  const capabilities = shallowRef<Readonly<Record<string, SourceCapabilitiesModel>>>({});
  const capabilityErrors = shallowRef<Readonly<Record<string, string>>>({});

  let connectedApiKey = '';
  let read: AbortController | null = null;
  let catalogRead: AbortController | null = null;
  /** The catalog read in flight, which a second caller joins instead of restarting. */
  let catalogLoad: Promise<void> | null = null;
  let catalogRequested = false;
  let action: AbortController | null = null;
  let capabilityRead = new AbortController();
  const capabilityRequested = new Set<string>();
  let inflight: Promise<void> | null = null;
  let again = false;
  let refreshFailed = false;
  let disposed = false;
  let timer: ReturnType<typeof setInterval> | null = null;
  /** The runs `collectNow` started, by id, watched until they end: their source, and since when they are not loaded. */
  const watchedRuns = new Map<string, { sourceId: string; missingSince?: number }>();

  const container = computed(() => containers.value.find((item) => item.id === containerId.value));
  /** Every loaded run of the open container, newest first. */
  const runs = computed(() =>
    Object.entries(runsByPipeline.value)
      .flatMap(([pipelineId, rows]) => rows.map((run) => (run.pipelineId ? run : { ...run, pipelineId })))
      .sort(newestFirst),
  );
  /** The subscriptions that follow a pipeline of the open container. */
  const visibleSubscriptions = computed(() =>
    subscriptions.value.filter((item) => pipelines.value.some((pipeline) => pipeline.id === item.pipelineId)),
  );
  const isOperator = computed(() => options.isOperator);
  const localWorkerEnabled = computed(() => options.localWorkerEnabled);
  const connectionManaged = computed(() => options.connectionManaged === true);
  /** Whether the session operates SCFD; without the account's role the server decides. */
  const canOperate = computed(() => options.isOperator !== false);
  /** The registered sources this instance has not turned on: never turned on, or turned off. */
  const availableCount = computed(() => catalog.value.filter((entry) => entry.state !== CatalogSourceState.On).length);

  /** Whether the session holds a scope; without a permission list the server decides. */
  function can(scope: string) {
    return options.permissions === undefined || options.permissions.includes(scope);
  }

  /** Whether the session may change the open container: an operator anywhere, a tenant in its private container. */
  function canWrite(scope: string) {
    return can(scope) && (options.isOperator !== false || container.value?.kind === ContainerKind.Private);
  }

  function sourceOf(id: string) {
    return sources.value.find((item) => item.id === id);
  }

  function pipelineOf(id: string) {
    return pipelines.value.find((item) => item.id === id);
  }

  function runsOf(pipelineId: string) {
    return runs.value.filter((run) => run.pipelineId === pipelineId);
  }

  function runStateOf(pipelineId: string): ReadState {
    return runStates.value[pipelineId] ?? ReadState.Loading;
  }

  /** The sections a source's adapter lists, on a runtime that enforces them. */
  function sectionsOf(sourceId: string) {
    return sourceSections(capabilities.value[sourceId]);
  }

  /** Whether a source's adapter is configured here and can capture. */
  function canCapture(sourceId: string) {
    const metadata = capabilities.value[sourceId];
    return metadata?.configuration.readiness === SourceReadiness.Ready && metadata.workKinds.includes(WorkKind.Capture);
  }

  /** The source as the Sources area shows it: sections, last collection and health. */
  function overviewOf(sourceId: string) {
    return overviews.value.find((item) => item.sourceId === sourceId);
  }

  function groupOf(groupId?: string) {
    return groupId ? groups.value.find((item) => item.id === groupId) : undefined;
  }

  /** A source's display name: the overview's, else the registry's name or handle. */
  function sourceName(sourceId: string) {
    const source = sourceOf(sourceId);
    return overviewOf(sourceId)?.name ?? source?.name ?? source?.handle ?? 'Source';
  }

  /** The adapter section a URL belongs to, if any. */
  function adapterSectionOf(sourceId: string, url?: string): SourceSection | undefined {
    return url ? sectionsOf(sourceId).find((section) => sameSection(url, section.url)) : undefined;
  }

  /** The adapter section a pipeline follows, if its address matches one. */
  function adapterOf(pipelineId: string) {
    const pipeline = pipelineOf(pipelineId);
    const owner = overviews.value.find((item) => item.sections.some((row) => row.pipelineId === pipelineId));
    const section = owner?.sections.find((item) => item.pipelineId === pipelineId);
    const sourceId = pipeline?.sourceId ?? owner?.sourceId;
    const url = pipeline?.scope.url ?? section?.url;
    return { pipeline, section, url, adapter: sourceId ? adapterSectionOf(sourceId, url) : undefined };
  }

  /** Names a section as the adapter does (`Fashion`), else by the name its collection was given. */
  function sectionLabel(pipelineId: string) {
    const { pipeline, section, url, adapter } = adapterOf(pipelineId);
    if (adapter) return adapter.label;
    if (pipeline && !url) return 'Whole source';
    return section?.name ?? pipeline?.name ?? 'Section';
  }

  /** A section's name and its language apart, as the adapter lists them: `Fashion` and `ru`. */
  function sectionParts(pipelineId: string): { name: string; locale?: string } {
    const adapter = adapterOf(pipelineId).adapter;
    if (!adapter) return { name: sectionLabel(pipelineId) };
    return { name: adapter.name ?? adapter.label, ...(adapter.locale ? { locale: adapter.locale } : {}) };
  }

  /** Names a pipeline as the section it follows. */
  function pipelineLabel(pipeline: PipelineModel) {
    return sectionLabel(pipeline.id);
  }

  function clearMessages() {
    failure.value = null;
    notice.value = null;
  }

  /** A failed background refresh reports once until a refresh succeeds. */
  function reportRefreshFailure(error?: ApiFailure) {
    const feedback = options.feedback;
    if (!feedback) {
      if (error) failure.value = message(error);
      return;
    }
    if (!error) {
      refreshFailed = false;
      return;
    }
    if (refreshFailed || error.status === HttpStatus.Unauthorized || error.code === CancelledCode) return;
    refreshFailed = true;
    feedback.notify({
      tone: NoticeTone.Danger,
      title: 'Could not refresh the workspace.',
      description: failureText(error),
    });
  }

  /**
   * Reports a failed tab read (a next page, a head refresh) as a danger notice. The tab's loader calls it once per
   * failure episode; a 401 and a cancellation never notify. Without a feedback bus the message lands in `failure`.
   */
  function reportReadFailure(title: string, error: ApiFailure) {
    if (error.status === HttpStatus.Unauthorized || error.code === CancelledCode) return;
    if (options.feedback) options.feedback.notify({ tone: NoticeTone.Danger, title, description: failureText(error) });
    else failure.value = message(error);
  }

  /**
   * Reports each watched run that ended failed or interrupted once, and forgets every run that ended, or that the
   * loaded runs have lacked for `WatchMissingMs`.
   */
  function reportWatchedRuns() {
    if (!watchedRuns.size) return;
    const now = Date.now();
    const loadedRuns = new Map(runs.value.map((run) => [run.id, run]));
    for (const [id, watched] of watchedRuns) {
      const run = loadedRuns.get(id);
      if (!run) {
        watched.missingSince ??= now;
        if (now - watched.missingSince >= WatchMissingMs) watchedRuns.delete(id);
        continue;
      }
      watched.missingSince = undefined;
      if (
        run.status === RunStatus.Completed ||
        run.status === RunStatus.Partial ||
        run.status === RunStatus.Cancelled
      ) {
        watchedRuns.delete(id);
        continue;
      }
      if (run.status !== RunStatus.Failed && run.status !== RunStatus.Interrupted) continue;
      watchedRuns.delete(id);
      const title = `${sourceName(watched.sourceId)} collection failed`;
      const problem = runProblem(run);
      const description = problem ? problem.sentence || problem.label : undefined;
      if (options.feedback)
        options.feedback.notify({ tone: NoticeTone.Danger, title, ...(description ? { description } : {}) });
      else failure.value = title;
    }
  }

  /** Reads each source's adapter metadata once per container; a failed read is asked again on the next refresh. */
  async function loadCapabilities(onlySourceId?: string) {
    const api = client.value;
    const current = containerId.value;
    if (!api || !current) return;
    const ids = [
      ...new Set([...sources.value.map((item) => item.id), ...pipelines.value.map((item) => item.sourceId)]),
    ].filter((id) => (!onlySourceId || id === onlySourceId) && !capabilityRequested.has(id));
    if (!ids.length) return;
    for (const id of ids) capabilityRequested.add(id);
    const signal = capabilityRead.signal;
    await Promise.all(
      ids.map(async (id) => {
        const result = await api.getSourceCapabilities(id, signal);
        if (disposed || signal.aborted || client.value !== api || containerId.value !== current) return;
        if (result.ok) {
          capabilities.value = { ...capabilities.value, [id]: result.value };
          capabilityErrors.value = { ...capabilityErrors.value, [id]: '' };
        } else {
          capabilityRequested.delete(id);
          capabilityErrors.value = {
            ...capabilityErrors.value,
            [id]: message(result.failure),
          };
        }
      }),
    );
  }

  /** Explicitly retries missing metadata without discarding the previous successful description. */
  function retryCapabilities(sourceId: string) {
    capabilityRequested.delete(sourceId);
    return loadCapabilities(sourceId);
  }

  /** Loads every pipeline's runs; the API lists runs per pipeline only. A read that hangs fails as timed out. */
  async function loadRuns(api: ScfdClient, current: string, signal: AbortSignal, onlyIds?: readonly string[]) {
    const ids = pipelines.value.map((item) => item.id).filter((id) => !onlyIds || onlyIds.includes(id));
    const reading = timed(signal);
    const results = await Promise.all(ids.map((id) => api.listRuns(id, reading)));
    if (signal.aborted || disposed || client.value !== api || containerId.value !== current) return;
    const next = { ...runsByPipeline.value };
    const states = { ...runStates.value };
    ids.forEach((id, index) => {
      const result = results[index];
      if (result?.ok) next[id] = result.value;
      states[id] = result?.ok ? ReadState.Ready : failedState(states[id] ?? ReadState.Loading);
    });
    const currentIds = new Set(pipelines.value.map((item) => item.id));
    runsByPipeline.value = Object.fromEntries(Object.entries(next).filter(([id]) => currentIds.has(id)));
    runStates.value = Object.fromEntries(Object.entries(states).filter(([id]) => currentIds.has(id)));
  }

  /** Retries only the requested histories; failed reads keep their last successful rows. */
  function retryRuns(ids?: readonly string[]) {
    const api = client.value;
    return api && containerId.value ? loadRuns(api, containerId.value, capabilityRead.signal, ids) : Promise.resolve();
  }

  /** Reads the subscriptions again after a failed read; a failure keeps the last successful rows. */
  async function retrySubscriptions() {
    const api = client.value;
    if (!api) return;
    const signal = capabilityRead.signal;
    const result = await api.listSubscriptions(timed(signal));
    if (signal.aborted || disposed || client.value !== api) return;
    if (result.ok) subscriptions.value = result.value;
    subscriptionState.value = result.ok ? ReadState.Ready : failedState(subscriptionState.value);
  }

  /**
   * Loads a container snapshot; an aborted or replaced connection cannot overwrite newer data. The overview shows as
   * soon as it arrives, and a read that hangs fails as timed out.
   */
  async function load() {
    const api = client.value;
    const current = containerId.value;
    if (!api || !current) return;
    read?.abort();
    const controller = new AbortController();
    read = controller;
    const superseded = () =>
      controller.signal.aborted || disposed || client.value !== api || containerId.value !== current;
    const reading = timed(controller.signal);
    try {
      const overviewRead = api.listSourceOverview(current, reading).then((result) => {
        // The source pages wait on the overview alone, so it lands without waiting for the other lists.
        if (result.ok && !superseded()) {
          overviews.value = result.value;
          overviewState.value = ReadState.Ready;
        }
        return result;
      });
      const [sourceResult, pipelineResult, overviewResult, groupResult, subscriptionResult] = await Promise.all([
        api.listSources(current, reading),
        api.listPipelines(current, reading),
        overviewRead,
        api.listSourceGroups(current, reading),
        api.listSubscriptions(reading),
      ]);
      if (superseded()) return;
      sourceListState.value = sourceResult.ok ? ReadState.Ready : failedState(sourceListState.value);
      if (sourceResult.ok) sources.value = sourceResult.value;
      if (pipelineResult.ok) pipelines.value = pipelineResult.value;
      // Capabilities need only the sources and pipelines, so they start before the runs.
      void loadCapabilities();
      if (!overviewResult.ok && sourceResult.ok) {
        // A failed summary refresh must not undo a successfully refreshed source gate.
        const registry = new Map(sourceResult.value.map((source) => [source.id, source]));
        overviews.value = overviews.value.map((overview) => {
          const source = registry.get(overview.sourceId);
          return source
            ? {
                ...overview,
                ...(overview.sourceState !== undefined ? { sourceState: source.state } : {}),
                permission: source.permission,
              }
            : overview;
        });
      }
      if (!overviewResult.ok) overviewState.value = failedState(overviewState.value);
      if (groupResult.ok) groups.value = groupResult.value;
      if (subscriptionResult.ok) subscriptions.value = subscriptionResult.value;
      subscriptionState.value = subscriptionResult.ok ? 'ready' : failedState(subscriptionState.value);
      await loadRuns(api, current, controller.signal);
      if (superseded()) return;
      const failedRead = [sourceResult, pipelineResult].find((result) => !result.ok);
      const overviewFailure = options.feedback && !overviewResult.ok ? overviewResult.failure : undefined;
      reportRefreshFailure(failedRead?.failure ?? overviewFailure);
      reportWatchedRuns();
      loaded.value = true;
      // The sidebar counts the available sources, so an operator's session reads the catalog once, outside the poll.
      if (!catalogRequested) void loadCatalog();
    } catch {
      if (!controller.signal.aborted) {
        sourceListState.value = failedState(sourceListState.value);
        overviewState.value = failedState(overviewState.value);
        subscriptionState.value = failedState(subscriptionState.value);
        if (options.feedback) reportRefreshFailure(ApiFailureFactory.create('protocol'));
        else failure.value = 'The console could not refresh. Try again.';
      }
    }
  }

  /** Reads the instance's source catalog, or joins the read in flight; the Available page calls it on mount. */
  function loadCatalog(): Promise<void> {
    return catalogLoad ?? readCatalog();
  }

  /** Reads the catalog afresh, replacing a read in flight; a switch calls it after the change. */
  function readCatalog(): Promise<void> {
    const api = client.value;
    if (!api || !canOperate.value) return Promise.resolve();
    catalogRequested = true;
    catalogRead?.abort();
    const controller = new AbortController();
    catalogRead = controller;
    const reading = (async () => {
      try {
        const result = await api.listSourceCatalog(controller.signal);
        if (controller.signal.aborted || disposed || client.value !== api) return;
        if (result.ok) catalog.value = result.value;
        catalogState.value = result.ok ? 'ready' : failedState(catalogState.value);
      } catch {
        if (!controller.signal.aborted) catalogState.value = failedState(catalogState.value);
      }
    })().finally(() => {
      if (catalogLoad === reading) catalogLoad = null;
    });
    catalogLoad = reading;
    return reading;
  }

  /** Refreshes the open container; a call during a refresh runs once more after it. */
  function refresh(): Promise<void> {
    if (!client.value || !containerId.value) return Promise.resolve();
    if (inflight) {
      again = true;
      return inflight;
    }
    const current = containerId.value;
    inflight = load().finally(() => {
      inflight = null;
      if (disposed || !client.value) return;
      if (again || containerId.value !== current) {
        again = false;
        void refresh();
      }
    });
    return inflight;
  }

  /**
   * Loads the visible registry before showing the workspace. A refused key or sign-in drops the client; any other
   * failure keeps it, so `retryConnect` can try again without a reload.
   */
  async function initialize(preferredContainerId?: string) {
    const api = client.value;
    if (!api) return;
    const controller = new AbortController();
    action?.abort();
    action = controller;
    connecting.value = true;
    pending.value = true;
    try {
      const [result, tenantResult] = await Promise.all([
        api.listContainers(controller.signal),
        api.listTenants(controller.signal),
      ]);
      if (disposed || controller.signal.aborted || client.value !== api) return;
      if (!result.ok) {
        failure.value = message(result.failure);
        const refused =
          result.failure.status === HttpStatus.Unauthorized || result.failure.status === HttpStatus.Forbidden;
        connectFailed.value = !refused;
        if (refused) {
          client.value = null;
          clearConnection();
        }
        return;
      }
      connectFailed.value = false;
      containers.value = result.value;
      failure.value = null;
      tenants.value = tenantResult.ok ? tenantResult.value : [];
      const chosen = result.value.find((item) => item.id === preferredContainerId) ?? result.value[0];
      containerId.value = chosen?.id ?? '';
      // A new container starts its own refresh; the session shows while that data arrives.
      if (!inflight) await refresh();
    } finally {
      if (!disposed && !controller.signal.aborted) {
        connecting.value = false;
        pending.value = false;
      }
    }
  }

  /** Connects again with the kept client after a failed connect, such as a gateway error during a deploy. */
  function retryConnect(): Promise<void> {
    return connectFailed.value && client.value ? initialize() : Promise.resolve();
  }

  function saveConnection() {
    if (!connectedApiKey) return;
    try {
      options.connectionStorage?.setItem(
        ConnectionKey,
        JSON.stringify({ apiKey: connectedApiKey, containerId: containerId.value }),
      );
    } catch {
      // A browser can block storage while allowing the current connection.
    }
  }

  function clearConnection() {
    connectedApiKey = '';
    try {
      options.connectionStorage?.removeItem(ConnectionKey);
    } catch {
      // A blocked store cannot restore a connection.
    }
  }

  async function connectWithKey(apiKey: string, preferredContainerId?: string) {
    const current = createScfdClient({ apiKey });
    client.value = current;
    await initialize(preferredContainerId);
    if (disposed || client.value !== current) return;
    connectedApiKey = apiKey;
    saveConnection();
  }

  function restoreConnection() {
    if (options.connectionManaged || !options.connectionStorage) return;
    try {
      const stored = options.connectionStorage.getItem(ConnectionKey);
      if (!stored) return;
      const session = JSON.parse(stored) as { apiKey?: unknown; containerId?: unknown } | null;
      if (typeof session?.apiKey === 'string' && session.apiKey.trim()) {
        const preferred = typeof session.containerId === 'string' ? session.containerId : undefined;
        void connectWithKey(session.apiKey, preferred);
      }
    } catch {
      clearConnection();
    }
  }

  /** Connects with an API key; only a console that owns its connection takes one. */
  async function connect(apiKey: string) {
    if (options.connectionManaged) return;
    const key = apiKey.trim();
    disconnect();
    await connectWithKey(key);
  }

  /** Cancels requests and removes the current connection and its data. */
  function disconnect() {
    clearConnection();
    capabilityRead.abort();
    capabilityRead = new AbortController();
    capabilityRequested.clear();
    capabilities.value = {};
    capabilityErrors.value = {};
    action?.abort();
    read?.abort();
    catalogRead?.abort();
    catalogLoad = null;
    catalogRequested = false;
    client.value = null;
    connectFailed.value = false;
    catalog.value = [];
    catalogState.value = ReadState.Loading;
    containers.value = [];
    sources.value = [];
    pipelines.value = [];
    runsByPipeline.value = {};
    runStates.value = {};
    overviews.value = [];
    groups.value = [];
    subscriptions.value = [];
    subscriptionState.value = ReadState.Loading;
    tenants.value = [];
    containerId.value = '';
    loaded.value = false;
    notice.value = null;
    failure.value = null;
    connecting.value = false;
    pending.value = false;
    watchedRuns.clear();
  }

  /**
   * Runs one explicit mutation; repeat clicks cannot issue duplicate requests. Resolves `true` on success. `quiet`
   * sends no success or failure notice, so the caller shows the outcome inline.
   */
  async function mutate<T>(
    operation: (api: ScfdClient, signal: AbortSignal) => Promise<Result<T, ApiFailure>>,
    success: string,
    { quiet = false }: ActionOptions = {},
  ): Promise<boolean> {
    if (!client.value || pending.value) return false;
    const api = client.value;
    const controller = new AbortController();
    action?.abort();
    action = controller;
    pending.value = true;
    failure.value = null;
    notice.value = null;
    try {
      const result = await operation(api, controller.signal);
      if (disposed || controller.signal.aborted || client.value !== api) return false;
      if (!result.ok) {
        if (quiet) {
          // The caller shows the failure inline.
        } else if (options.feedback) {
          // A cancelled action and an expired session are not errors to report.
          if (result.failure.code !== CancelledCode && result.failure.status !== HttpStatus.Unauthorized)
            options.feedback.notify({ tone: NoticeTone.Danger, title: failureText(result.failure) });
        } else failure.value = message(result.failure);
        // A multi-request action or a lost response may already have changed server state.
        await refresh();
        return false;
      }
      if (quiet) {
        // The caller shows the change inline.
      } else if (options.feedback) options.feedback.notify({ tone: NoticeTone.Success, title: success });
      else notice.value = success;
      await refresh();
      return true;
    } finally {
      if (!disposed && !controller.signal.aborted) pending.value = false;
    }
  }

  /** Creates the shared pool container and opens it. */
  function createPool() {
    return mutate(async (api, signal) => {
      const result = await api.createContainer({ kind: ContainerKind.Pool }, signal);
      if (result.ok && !signal.aborted) {
        containers.value = [...containers.value, result.value];
        containerId.value = result.value.id;
      }
      return result;
    }, 'Shared pool created.');
  }

  function registerTenant(name: string) {
    return mutate(async (api, signal) => {
      const result = await api.registerTenant({ slug: name, name }, signal);
      if (result.ok && !signal.aborted) tenants.value = [...tenants.value, result.value];
      return result;
    }, 'Subscriber registered.');
  }

  /** Declares a pipeline from a source and one of its sections; resolves the new pipeline, or nothing on failure. */
  async function declarePipeline(draft: PipelineDraft): Promise<PipelineModel | undefined> {
    if (!canCapture(draft.sourceId)) return undefined;
    let created: PipelineModel | undefined;
    await mutate(async (api, signal) => {
      const result = await api.declarePipeline(
        {
          containerId: containerId.value,
          sourceId: draft.sourceId,
          name: draft.name?.trim() || undefined,
          scope: draft.sectionUrl ? { url: draft.sectionUrl, restrictToPath: draft.restrictToPath ?? true } : {},
          pinned: true,
          ai: 'off',
          schedules: [
            {
              kind: WorkKind.Capture,
              mode: ScheduleMode.Interval,
              every: `PT${draft.everyMinutes}M`,
              enabled: draft.scheduleEnabled,
              timeZone: DefaultTimeZone,
            },
          ],
        },
        signal,
      );
      if (result.ok && !signal.aborted) created = result.value;
      return result;
    }, 'Section turned on.');
    return created;
  }

  function savePipeline(id: string, update: PipelineUpdate) {
    return mutate((api, signal) => api.updatePipeline(id, update, signal), 'Section saved.');
  }

  /** Saves a custom URL as a pinned pipeline without starting or scheduling a collection. */
  async function declareCustomPipeline(sourceId: string, url: string, limits: PipelineUpdate['limits']) {
    if (!canOperate.value || !canWrite('pipelines:manage') || !containerId.value) return undefined;
    const profileUrl = url.trim();
    let name = profileUrl;
    try {
      const path = new URL(profileUrl).pathname.replace(EdgeSlashes, '');
      if (path) name = decodeURIComponent(path);
    } catch {
      // Registration still validates the original URL; its label falls back to the supplied address.
    }
    let created: PipelineModel | undefined;
    await mutate(async (api, signal) => {
      const result = await api.declarePipeline(
        {
          containerId: containerId.value,
          sourceId,
          name: name.slice(0, 200),
          scope: { url: profileUrl, restrictToPath: false, parameters: {} },
          limits,
          pinned: true,
          ai: 'off',
          schedules: [],
        },
        signal,
      );
      if (result.ok && !signal.aborted) created = result.value;
      return result;
    }, 'Profile saved. No collection is scheduled.');
    return created;
  }

  /** Changes run bounds without changing the saved identity, scope or schedules. */
  function savePipelineLimits(id: string, limits: NonNullable<PipelineUpdate['limits']>) {
    const pipeline = pipelineOf(id);
    if (!pipeline || !canOperate.value || !canWrite('pipelines:manage')) return Promise.resolve(false);
    return savePipeline(id, { ...updateOf(pipeline), limits });
  }

  function startRun(pipelineId: string, kind: WorkKind = WorkKind.Capture) {
    return mutate((api, signal) => api.startRun(pipelineId, kind, signal), 'Collection queued.');
  }

  function cancelRun(id: string) {
    return mutate((api, signal) => api.cancelRun(id, signal), 'Collection cancelled.');
  }

  function setPipelinePaused(id: string, paused: boolean) {
    return mutate((api, signal) => api.setPipelinePaused(id, paused, signal), 'Section updated.');
  }

  /** A pipeline's saved schedules as an update writes them back. @internal */
  function scheduleRows(pipeline: PipelineModel): Omit<ScheduleModel, 'id' | 'nextDueAtUtc'>[] {
    return pipeline.schedules.map(({ kind, mode, every, maxEvery, cron, timeZone, window, enabled, stage }) => ({
      kind,
      mode,
      timeZone,
      enabled,
      ...(every ? { every } : {}),
      ...(maxEvery ? { maxEvery } : {}),
      ...(cron ? { cron } : {}),
      ...(window ? { window } : {}),
      ...(stage ? { stage } : {}),
    }));
  }

  /** Sets one kind's schedule in a row list: an interval at `every`, on or off. @internal */
  function withSchedule(
    rows: Omit<ScheduleModel, 'id' | 'nextDueAtUtc'>[],
    kind: WorkKind,
    every: string | undefined,
    enabled: boolean,
  ) {
    const index = rows.findIndex((row) => row.kind === kind);
    if (index < 0) {
      if (enabled && every) rows.push({ kind, mode: ScheduleMode.Interval, every, enabled, timeZone: DefaultTimeZone });
      return rows;
    }
    const current = rows[index]!;
    rows[index] = {
      ...current,
      enabled,
      ...(every ? { mode: ScheduleMode.Interval, every } : {}),
    };
    return rows;
  }

  /** The update that keeps a pipeline as saved; a change edits its rows. @internal */
  function updateOf(pipeline: PipelineModel, schedules = scheduleRows(pipeline)): PipelineUpdate {
    return {
      ...(pipeline.name ? { name: pipeline.name } : {}),
      scope: pipeline.scope,
      schedules,
    };
  }

  /**
   * Turns a section's collecting on or off. On, a section nobody collects yet gets its own pipeline from the section's
   * URL, never a typed one; an existing one enables its capture and resumes. Off disables its capture schedule.
   */
  async function setSectionCollecting(sourceId: string, section: SourceSection, on: boolean): Promise<boolean> {
    const existing = pipelines.value.find(
      (pipeline) =>
        pipeline.sourceId === sourceId && !!pipeline.scope.url && sameSection(pipeline.scope.url, section.url),
    );
    if (!existing) {
      if (!on) return true;
      const created = await declarePipeline({
        sourceId,
        name: `${sourceName(sourceId)} · ${section.label}`,
        sectionUrl: section.url,
        restrictToPath: section.restrictToPath ?? true,
        everyMinutes: 360,
        scheduleEnabled: true,
      });
      return created !== undefined;
    }
    return setPipelineCollecting(existing.id, on, section.label);
  }

  /** Turns an existing section's collecting on — its capture enabled, the section resumed — or off. */
  function setPipelineCollecting(pipelineId: string, on: boolean, label = sectionLabel(pipelineId)) {
    const existing = pipelineOf(pipelineId);
    if (!existing) return Promise.resolve(false);
    const capture = existing.schedules.find((row) => row.kind === WorkKind.Capture);
    const rows = withSchedule(scheduleRows(existing), 'capture', capture?.every ?? DefaultCaptureEvery, on);
    return mutate(
      async (api, signal) => {
        const saved = await api.updatePipeline(existing.id, updateOf(existing, rows), signal);
        if (!saved.ok || !on || existing.state !== PipelineState.Paused) return saved;
        return api.setPipelinePaused(existing.id, false, signal);
      },
      on ? `${label} is collected.` : `${label} is no longer collected.`,
    );
  }

  /** Changes how often a section is collected and checked, and where it stops. */
  function saveSectionSchedule(pipelineId: string, change: SectionScheduleChange) {
    const pipeline = pipelineOf(pipelineId);
    if (!pipeline) return Promise.resolve(false);
    let rows = scheduleRows(pipeline);
    if (change.everyHours !== undefined) {
      const capture = rows.find((row) => row.kind === WorkKind.Capture);
      rows = withSchedule(rows, 'capture', `PT${change.everyHours}H`, capture?.enabled ?? true);
    }
    if (change.check !== undefined)
      rows = withSchedule(
        rows,
        'check',
        change.check === CheckChoice.Off ? undefined : CheckEvery[change.check],
        change.check !== CheckChoice.Off,
      );
    const update: PipelineUpdate = {
      ...updateOf(pipeline, rows),
      ...(change.maxPages !== undefined ? { limits: { maxPages: change.maxPages } } : {}),
    };
    return mutate(
      (api, signal) => api.updatePipeline(pipelineId, update, signal),
      `${sectionLabel(pipelineId)} saved.`,
    );
  }

  /**
   * Queues the configured entry stage for each enabled section, including legacy capture. The session watches each
   * run it starts and reports one that later ends failed.
   */
  function collectNow(sourceId: string, options?: ActionOptions) {
    const source = sourceOf(sourceId);
    if (source && source.state !== SourceState.Active) return Promise.resolve(false);
    const sections = overviewOf(sourceId)
      ?.sections.filter((section) => !section.paused && (section.postFollowUpCaptureKind || section.collecting))
      .map((item) => ({ id: item.pipelineId, kind: item.postFollowUpCaptureKind ?? WorkKind.Capture }));
    if (!sections?.length) return Promise.resolve(false);
    return mutate(
      async (api, signal) => {
        let last: Result<RunModel, ApiFailure> | undefined;
        for (const section of sections) {
          last = await api.startRun(section.id, section.kind, signal);
          if (!last.ok) return last;
          watchedRuns.set(last.value.id, { sourceId });
        }
        return last!;
      },
      sections.length === 1 ? 'Source run queued.' : `${sections.length} source runs queued.`,
      options,
    );
  }

  /**
   * Cancels each queued or running run of a source's sections, one after another, as one action: the loaded runs of
   * its pipelines, and its last collection while that is active and not among them. Resolves `true` once all stopped.
   */
  function stopSourceRuns(sourceId: string, options?: ActionOptions) {
    const active = (status: RunStatus) => status === RunStatus.Queued || status === RunStatus.Running;
    const ids = pipelines.value
      .filter((pipeline) => pipeline.sourceId === sourceId)
      .flatMap((pipeline) => runsOf(pipeline.id))
      .filter((run) => active(run.status))
      .map((run) => run.id);
    const last = overviewOf(sourceId)?.lastPostFollowUpCapture;
    if (last && active(last.status) && !runs.value.some((run) => run.id === last.runId)) ids.push(last.runId);
    if (!ids.length) return Promise.resolve(false);
    return mutate(
      async (api, signal) => {
        let result: Result<RunModel, ApiFailure> | undefined;
        for (const id of ids) {
          result = await api.cancelRun(id, signal);
          if (!result.ok) return result;
        }
        return result!;
      },
      'Collection stopped.',
      options,
    );
  }

  /** Changes the source's master gate while preserving every section's individual settings. */
  function setSourcePaused(sourceId: string, paused: boolean, options?: ActionOptions) {
    const overview = overviewOf(sourceId);
    const reason = sourcePauseReason(overview?.sourceState, overview?.sourceState !== undefined);
    if (reason) {
      if (!options?.quiet) failure.value = reason;
      return Promise.resolve(false);
    }
    return mutate(
      (api, signal) => api.updateSource(sourceId, { paused }, signal),
      paused ? `${sourceName(sourceId)} is disabled.` : `${sourceName(sourceId)} is enabled.`,
      options,
    );
  }

  /**
   * Turns a catalog entry on or off for this instance. A `new` entry is set up first, so a failure keeps the entry as
   * it was; `name` words the notice when the catalog is not loaded. Resolves `true` on success.
   */
  async function setCatalogSourceTurnedOn(key: string, turnedOn: boolean, name?: string) {
    const label = name ?? catalog.value.find((entry) => entry.key === key)?.name ?? key;
    const done = await mutate(
      async (api, signal) => {
        const result = await api.setCatalogSourceTurnedOn(key, turnedOn, signal);
        if (result.ok && !signal.aborted)
          catalog.value = catalog.value.map((entry) => (entry.key === key ? result.value : entry));
        return result;
      },
      turnedOn ? `${label} is turned on.` : `${label} is turned off.`,
    );
    await readCatalog();
    return done;
  }

  /** Sets the gap between two page reads of a source. */
  function setReadingPace(sourceId: string, minDelayMs: number) {
    return mutate(
      (api, signal) => api.setSourceReading(sourceId, { minDelayMs }, signal),
      `Reading pace saved: a page every ${minDelayMs / 1000} s.`,
    );
  }

  /** Sets a source's display name or group. */
  function updateSource(sourceId: string, update: SourceUpdate) {
    return mutate((api, signal) => api.updateSource(sourceId, update, signal), `${sourceName(sourceId)} saved.`);
  }

  /** Declares a group in the open container; resolves the group, or nothing on failure. */
  async function createGroup(name: string, description?: string): Promise<SourceGroupModel | undefined> {
    let created: SourceGroupModel | undefined;
    const trimmed = description?.trim();
    await mutate(async (api, signal) => {
      const result = await api.createSourceGroup(
        { containerId: containerId.value, name: name.trim(), ...(trimmed ? { description: trimmed } : {}) },
        signal,
      );
      if (result.ok && !signal.aborted) created = result.value;
      return result;
    }, `Group ${name.trim()} created.`);
    return created;
  }

  /** Reads a source's posts, newest first; the caller holds them. */
  function readSourcePosts(
    sourceId: string,
    signal?: AbortSignal,
  ): Promise<Result<readonly SourcePostModel[], ApiFailure>> {
    const api = client.value;
    return api
      ? api.listSourcePosts(sourceId, SourcePostsLimit, signal)
      : Promise.resolve(ResultExtensions.fail(offline()));
  }

  function querySourcePosts(sourceId: string, query: SourcePostQuery, signal?: AbortSignal) {
    const api = client.value;
    return api ? api.querySourcePosts(sourceId, query, signal) : Promise.resolve(ResultExtensions.fail(offline()));
  }

  /** Reads one page of a source's processed posts. */
  function querySourceProcessed(sourceId: string, query: SourceProcessedQuery, signal?: AbortSignal) {
    const api = client.value;
    return api?.querySourceProcessed
      ? api.querySourceProcessed(sourceId, query, signal)
      : Promise.resolve(ResultExtensions.fail(offline()));
  }

  /** Reads one processed post in full: its tags, extraction with quotes, and each AI pass. */
  function readSourceProcessedPost(
    sourceId: string,
    postId: string,
    signal?: AbortSignal,
  ): Promise<Result<SourceProcessedPostDetailsModel, ApiFailure>> {
    const api = client.value;
    return api?.getSourceProcessedPost
      ? api.getSourceProcessedPost(sourceId, postId, signal)
      : Promise.resolve(ResultExtensions.fail(offline()));
  }

  /** Searches the open container's subjects. */
  function searchSubjects(query: SubjectSearchQuery, signal?: AbortSignal) {
    const subjects = client.value?.subjects;
    return subjects
      ? subjects.search(containerId.value, query, signal)
      : Promise.resolve(ResultExtensions.fail(offline()));
  }

  /** Reads one subject of the open container with its occurrences by year. */
  function readSubject(subjectId: string, signal?: AbortSignal) {
    const subjects = client.value?.subjects;
    return subjects
      ? subjects.get(containerId.value, subjectId, signal)
      : Promise.resolve(ResultExtensions.fail(offline()));
  }

  /** Reads one page of a subject's posts. */
  function readSubjectPosts(subjectId: string, query: SubjectPostsQuery, signal?: AbortSignal) {
    const subjects = client.value?.subjects;
    return subjects
      ? subjects.posts(containerId.value, subjectId, query, signal)
      : Promise.resolve(ResultExtensions.fail(offline()));
  }

  /** Reads the open container's occurrences in a window. */
  function readSubjectCalendar(query: SubjectCalendarQuery, signal?: AbortSignal) {
    const subjects = client.value?.subjects;
    return subjects
      ? subjects.calendar(containerId.value, query, signal)
      : Promise.resolve(ResultExtensions.fail(offline()));
  }

  /** Reads a post's facts and revisions together. */
  async function readPost(postId: string, signal?: AbortSignal): Promise<Result<PostDetails, ApiFailure>> {
    const api = client.value;
    if (!api) return ResultExtensions.fail(offline());
    const [post, revisions] = await Promise.all([
      api.getPost(postId, containerId.value, signal),
      api.listPostRevisions(postId, signal, containerId.value),
    ]);
    if (!post.ok) return post;
    return ResultExtensions.ok({ post: post.value, revisions: revisions.ok ? revisions.value : [] });
  }

  /** Reads derived output for the post's captures from this source. */
  function readPostProcessing(
    sourceId: string,
    postId: string,
    signal?: AbortSignal,
  ): Promise<Result<readonly PostProcessingModel[], ApiFailure>> {
    const api = client.value;
    return api?.listPostProcessing
      ? api.listPostProcessing(postId, containerId.value, signal, sourceId)
      : Promise.resolve(ResultExtensions.fail(offline()));
  }

  function subscribe(draft: SubscriptionDraft) {
    const tag = draft.tag?.trim();
    return mutate(
      (api, signal) =>
        api.subscribe(
          {
            tenantId: draft.tenantId,
            containerId: containerId.value,
            pipelineId: draft.pipelineId,
            schema: 'wow2.event.v1',
            ...(tag ? { filterKey: `tag:${tag}` } : {}),
          },
          signal,
        ),
      'Subscription created.',
    );
  }

  /** Pulls a subscription's next delivery page from `cursor`; resolves the page, or nothing on failure. */
  async function pull(subscriptionId: string, cursor?: string): Promise<CursorPage<DeliveryEvent> | undefined> {
    let page: CursorPage<DeliveryEvent> | undefined;
    await mutate(async (api, signal) => {
      const result = await api.pull(subscriptionId, cursor || undefined, signal);
      if (result.ok && !signal.aborted) page = result.value;
      return result;
    }, 'Delivery cursor advanced.');
    return page;
  }

  watch(
    containerId,
    () => {
      saveConnection();
      read?.abort();
      refreshFailed = false;
      capabilityRead.abort();
      capabilityRead = new AbortController();
      capabilityRequested.clear();
      focusedPipelineId.value = '';
      loaded.value = false;
      sources.value = [];
      sourceListState.value = ReadState.Loading;
      pipelines.value = [];
      runsByPipeline.value = {};
      runStates.value = {};
      overviews.value = [];
      overviewState.value = ReadState.Loading;
      groups.value = [];
      capabilities.value = {};
      capabilityErrors.value = {};
      void refresh();
    },
    { flush: 'sync' },
  );

  onMounted(() => {
    if (client.value) void initialize();
    else restoreConnection();
    timer = setInterval(() => {
      if (document.visibilityState !== HiddenVisibility) void refresh();
    }, options.refreshIntervalMs ?? DefaultRefreshMs);
  });

  onScopeDispose(() => {
    disposed = true;
    capabilityRead.abort();
    action?.abort();
    read?.abort();
    catalogRead?.abort();
    if (timer) clearInterval(timer);
  });

  return {
    client: client as Readonly<ShallowRef<ScfdClient | null>>,
    connecting: connecting as Readonly<Ref<boolean>>,
    connectFailed: connectFailed as Readonly<Ref<boolean>>,
    connected,
    connectionManaged,
    hasConnectionStorage: computed(() => options.connectionStorage !== undefined),
    pending: pending as Readonly<Ref<boolean>>,
    failure,
    notice,
    containers: containers as Readonly<ShallowRef<readonly ContainerModel[]>>,
    container,
    containerId,
    focusedPipelineId,
    loaded: loaded as Readonly<Ref<boolean>>,
    tenants: tenants as Readonly<ShallowRef<readonly TenantModel[]>>,
    sources: sources as Readonly<ShallowRef<readonly SourceModel[]>>,
    sourceListState: sourceListState as Readonly<Ref<ReadState>>,
    pipelines: pipelines as Readonly<ShallowRef<readonly PipelineModel[]>>,
    runs,
    overviews: overviews as Readonly<ShallowRef<readonly SourceOverviewModel[]>>,
    overviewState: overviewState as Readonly<Ref<ReadState>>,
    groups: groups as Readonly<ShallowRef<readonly SourceGroupModel[]>>,
    catalog: catalog as Readonly<ShallowRef<readonly CatalogSourceModel[]>>,
    catalogState: catalogState as Readonly<Ref<ReadState>>,
    availableCount,
    subscriptions: visibleSubscriptions,
    subscriptionState: subscriptionState as Readonly<Ref<ReadState>>,
    capabilities: capabilities as Readonly<ShallowRef<Readonly<Record<string, SourceCapabilitiesModel>>>>,
    capabilityErrors: capabilityErrors as Readonly<ShallowRef<Readonly<Record<string, string>>>>,
    isOperator: isOperator as ComputedRef<boolean | undefined>,
    localWorkerEnabled: localWorkerEnabled as ComputedRef<boolean | undefined>,
    navigation: computed(() => options.navigation),
    canOperate,
    can,
    canWrite,
    canCapture,
    sourceOf,
    pipelineOf,
    runsOf,
    runStateOf,
    retryRuns,
    retrySubscriptions,
    reportReadFailure,
    retryCapabilities,
    sectionsOf,
    overviewOf,
    groupOf,
    sourceName,
    adapterSectionOf,
    sectionLabel,
    sectionParts,
    pipelineLabel,
    clearMessages,
    refresh,
    loadCatalog,
    connect,
    retryConnect,
    disconnect,
    createPool,
    registerTenant,
    declarePipeline,
    declareCustomPipeline,
    savePipeline,
    savePipelineLimits,
    startRun,
    cancelRun,
    setPipelinePaused,
    subscribe,
    pull,
    setSectionCollecting,
    setPipelineCollecting,
    saveSectionSchedule,
    collectNow,
    stopSourceRuns,
    setSourcePaused,
    setCatalogSourceTurnedOn,
    setReadingPace,
    updateSource,
    createGroup,
    readSourcePosts,
    querySourcePosts,
    readPost,
    canReadPostProcessing,
    readPostProcessing,
    canReadProcessed,
    querySourceProcessed,
    readSourceProcessedPost,
    pageTitle,
    canReadSubjects,
    searchSubjects,
    readSubject,
    readSubjectPosts,
    readSubjectCalendar,
  };
}

/** One console session: the connection, the open container's data and its actions. */
export type ScfdConsole = ReturnType<typeof createScfdConsole>;

export const ScfdConsoleKey: InjectionKey<ScfdConsole> = Symbol('scfd.console');

/** Shares a console session with every panel below the calling component. */
export function provideScfdConsole(session: ScfdConsole) {
  provide(ScfdConsoleKey, session);
}

/** Reads the console session a `ScfdConsoleProvider` shares. */
export function useScfdConsole(): ScfdConsole {
  const session = inject(ScfdConsoleKey, null);
  if (!session) throw new Error('SCFD console panels need a ScfdConsoleProvider above them.');
  return session;
}
