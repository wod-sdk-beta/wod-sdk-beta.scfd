import {
  computed,
  inject,
  onMounted,
  onScopeDispose,
  provide,
  ref,
  shallowReadonly,
  shallowRef,
  type InjectionKey,
} from 'vue';
import { NoticeTone, type FeedbackBus } from '@wod-sdk-beta/fe/feedback';
import { ApiFailureFactory, type ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions, type Result } from '@wod-sdk-beta/fe/foundation/results';
import {
  type SubjectCalendarQuery,
  type SubjectPostsQuery,
  type SubjectSearchQuery,
  type PipelineModel,
  type PipelineUpdate,
  type PostModel,
  type PostRevisionModel,
  type RunModel,
  type ScheduleModel,
  type ContentSourcePostQuery,
  type ContentSourceProcessedQuery,
  RunStatus,
  ScheduleModeType,
  CatalogContentSourceState,
  PipelineStatus,
  ContentSourceStatus,
  WorkType,
  ContentSourceReadinessType,
  ScfdScopeConstants,
  type ScfdScope,
} from '../../contracts';
import type { PipelineStageKind } from '../../contracts/PipelineStagesModel';
import { createScfdClient, type ScfdClient } from '../../kit';
import { failureText } from './FailureText';
import { sameSection, contentSourceSections, type ContentSourceSection } from './ContentSourceSections';
import { runProblem } from './ContentSourceWords';
import { isActiveRun } from './ConsoleFormat';
import { ContentSourceTab } from './ContentSourceTab';
import { PipelineTab } from './PipelineTab';
import { createConsolePool } from './ConsolePool';
import { isUnansweredWrite, timed, UnansweredWrite, writeDeadline } from './ConsoleRead';
import { ConsoleRouterKey, type ConsoleRouter } from './UseFilterAddress';
import { CheckChoice } from './CheckChoice';
import { PlaceKind } from './PlaceKind';
import { HttpStatus } from './HttpStatus';
import { ReadState } from './ReadState';

/** The failure code of a request the caller cancelled. @internal */
const CancelledCode = 'cancelled';

/** Why no schedule is written back while a stage change is unread. @internal */
const UnreadStageChange = ApiFailureFactory.create('transport', undefined, {
  detail: 'The pipelines could not be read since a stage changed. Try again once they load.',
});

/** The slashes at either end of a path. @internal */
const EdgeSlashes = /^\/+|\/+$/g;

/** The longest subscriber slug the server takes (characters). @internal */
const SlugMaxLength = 63;

/** A combining mark or an apostrophe, which a slug drops rather than splits on. @internal */
const SlugDroppedMarks = /[\u0300-\u036f'`’‘ʻʼ]/g;

/** A run of characters a slug does not take. @internal */
const NonSlugRuns = /[^a-z0-9]+/g;

/** The hyphens at either end of a slug. @internal */
const EdgeHyphens = /^-+|-+$/g;

export type { PipelineTab, ContentSourceTab };

/** How an action reports its outcome. */
export interface ActionOptions {
  /** No success or failure notice: the caller shows the outcome inline. */
  readonly quiet?: boolean;
  /** Receives why the server refused the action, for a caller that shows it inline. */
  readonly onFailure?: (reason: string) => void;
  /** The action got no answer and may have landed: the console says so itself, and `onFailure` is not called. */
  readonly onUnanswered?: () => void;
}

/** Names a place in the console, so a panel can link to it without knowing the host app's routes. */
export type ConsolePlace =
  | { readonly kind: typeof PlaceKind.Home }
  | { readonly kind: typeof PlaceKind.Sources; readonly publisher?: string }
  /** The registered sources this instance has not turned on, for operators. */
  | { readonly kind: typeof PlaceKind.Available }
  | {
      readonly kind: typeof PlaceKind.Source;
      readonly id: string;
      readonly tab?: ContentSourceTab;
      readonly post?: string;
      /** A processed post's page: what the AI passes made of the post; `post` opens the captured post itself. */
      readonly processed?: string;
      readonly run?: string;
      /** The Runs tab narrowed to one UTC day, `YYYY-MM-DD` (`?day=`); other tabs ignore it. */
      readonly day?: string;
      /** The Runs tab's chosen chip, `attention` or a section's pipeline (`?filter=`); other tabs ignore it. */
      readonly filter?: string;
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
export interface SectionScheduleUpdate {
  /** Collect every this many hours. */
  readonly everyHours?: number;
  readonly check?: SectionCheck;
  /** Stop after this many pages, 1 to 20. */
  readonly maxPages?: number;
}

/** A post opened in full: its facts and its revisions, newest first, or none when they could not be read. */
export interface PostDetails {
  readonly post: PostModel;
  readonly revisions: readonly PostRevisionModel[] | undefined;
}

/** Lets panels link to places: the host app resolves each place to its own route. */
export interface ConsoleNavigation {
  /** The place's address, for the link's `href`. */
  href(place: ConsolePlace): string;
  /** Opens the place in the app, without reloading the page. */
  go(place: ConsolePlace): void;
  /** The host's router, which then holds the page filters; omitted, they sit in the window's address. */
  readonly router?: ConsoleRouter;
}

/** Configures one console session. Pass a reactive object, such as a component's props, to keep the fields live. */
export interface ScfdConsoleOptions {
  /** The connected client; without one the console waits for an API key or a sign-in. */
  readonly client?: ScfdClient;
  /** The embedding app owns the connection: the console offers no key form and no disconnect. */
  readonly connectionManaged?: boolean;
  /** Where an opted-in local tab keeps its key between reloads. */
  readonly connectionStorage?: Storage;
  /** The signed-in scopes; omitted, scopes hide no action and the server decides, save for an operator's own key. */
  readonly permissions?: readonly string[];
  /**
   * Whether the account operates SCFD; a tenant runs, pauses and edits no pipeline, whatever its scopes. Omitted, the
   * session operates nothing, save for a key the console connected itself, which the server answers for.
   */
  readonly isOperator?: boolean;
  /** Whether this server runs a capture worker; `false` explains why queued runs wait. */
  readonly localWorkerEnabled?: boolean;
  /** Resolves and opens places; omitted, panels show names without links. */
  readonly navigation?: ConsoleNavigation;
  /** Sends action and refresh notices to the host's feedback bus. */
  readonly feedback?: FeedbackBus;
  /** How often the pool refreshes while the tab is visible. Default 5 seconds. */
  readonly refreshIntervalMs?: number;
}

/** The new pipeline a source and one of its sections describe. */
interface PipelineDraft {
  readonly contentSourceId: string;
  readonly name?: string;
  /** The chosen section's URL; omitted, the pipeline follows the whole source. */
  readonly sectionUrl?: string;
  readonly isRestrictedToPath?: boolean;
  readonly everyMinutes: number;
  readonly scheduleEnabled: boolean;
}

/** The subscription a tenant takes on a pipeline. */
export interface SubscriptionDraft {
  readonly tenantId: string;
  readonly pipelineId: string;
  readonly tag?: string;
}

/** The time zone a new schedule keeps when the console creates it. @internal */
const DefaultTimeZone = 'Asia/Tashkent';
/** The scopes that change sources and run or change pipelines, which the server allows an operator alone. @internal */
const OperatorScopes: readonly ScfdScope[] = [
  ScfdScopeConstants.contentSourcesManage,
  ScfdScopeConstants.pipelinesRun,
  ScfdScopeConstants.pipelinesManage,
];
/** Every scope, which an operator's key holds. @internal */
const EveryScope: readonly string[] = Object.values(ScfdScopeConstants);
/** A section turned on collects every six hours until an operator changes it. @internal */
const DefaultCaptureEvery = 'PT6H';
/** The intervals a check for changes runs at. @internal */
const CheckEvery: Record<Exclude<SectionCheck, 'off'>, string> = { daily: 'P1D', weekly: 'P7D' };

const ConnectionKey = 'scfd.console.connection';
/** A watched run the loaded runs lack this long is forgotten. @internal */
const WatchMissingMs = 10 * 60_000;

/** A subscriber's slug from its name: lowercase letters and digits, every other run one hyphen. @internal */
function slugOf(name: string) {
  return name
    .normalize('NFKD')
    .toLowerCase()
    .replace(SlugDroppedMarks, '')
    .replace(NonSlugRuns, '-')
    .replace(EdgeHyphens, '')
    .slice(0, SlugMaxLength)
    .replace(EdgeHyphens, '');
}

/** Whether the server refused the caller, which another try with the same key or sign-in cannot change. @internal */
function isRefused(failure: ApiFailure) {
  return failure.status === HttpStatus.Unauthorized || failure.status === HttpStatus.Forbidden;
}

/** Creates the console's shared session: connection, pool, data and every mutation; call it from setup. */
export function createScfdConsole(options: ScfdConsoleOptions) {
  const client = shallowRef<ScfdClient | null>(options.client ?? null);
  /** What the open page names its last crumb, such as a processed post's title; the host's trail reads it. */
  const pageTitle = shallowRef<string>();
  const connecting = ref(client.value !== null);
  /** Whether the last connect failed for a reason other than access, keeping the client so `retryConnect` can retry. */
  const connectFailed = ref(false);
  const connected = computed(() => client.value !== null && !connecting.value && !connectFailed.value);
  const pending = ref(false);
  const failure = ref<string | null>(null);
  const notice = ref<string | null>(null);
  const focusedPipelineId = ref('');

  /** Set by a stage write and cleared by a later pipelines read: until then the pool may hold its old schedule. */
  const isStageUnread = ref(false);
  const isOperatorKey = ref(false);

  let connectedApiKey = '';
  let action: AbortController | null = null;
  let refreshFailed = false;
  let disposed = false;
  /** The runs `collectNow` started, by id, watched until they end: their source, and since when they are not loaded. */
  const watchedRuns = new Map<string, { contentSourceId: string; missingSince?: number }>();

  const pool = createConsolePool({
    canReadCatalog: () => canOperate.value,
    refreshIntervalMs: options.refreshIntervalMs,
    onRefreshed(error) {
      // A failing refresh reports once, until one succeeds.
      if (error && !refreshFailed) report(error, 'Could not refresh the workspace.');
      refreshFailed = error !== undefined;
      if (pool.pipelines.state.value === ReadState.Ready) isStageUnread.value = false;
      reportWatchedRuns();
    },
  });
  const { runs, capabilities } = pool;
  const { data: sources } = pool.sources;
  const { data: pipelines } = pool.pipelines;
  const { data: overviews } = pool.overviews;
  const { data: publishers } = pool.publishers;
  const { data: tenants } = pool.tenants;
  const { data: catalog } = pool.catalog;

  const localWorkerEnabled = computed(() => options.localWorkerEnabled);
  const connectionManaged = computed(() => options.connectionManaged === true);
  /** Whether the session operates SCFD: as the host says, else as the server answered for the console's own key. */
  const canOperate = computed(() => options.isOperator ?? isOperatorKey.value);
  /** The registered sources this instance has not turned on: never turned on, or turned off. */
  const availableCount = computed(
    () => catalog.value.filter((entry) => entry.status !== CatalogContentSourceState.On).length,
  );

  /** The scopes the session holds: as the host says, or every one for an operator's key; else nobody told. */
  const permissions = computed(() => options.permissions ?? (isOperatorKey.value ? EveryScope : undefined));
  /** Whether the session's scopes are known; until they are, the server alone decides. */
  const arePermissionsKnown = computed(() => permissions.value !== undefined);

  /** Whether the session may act under a scope; without a permission list the server decides. */
  function can(scope: ScfdScope) {
    if (!canOperate.value && OperatorScopes.includes(scope)) return false;
    return permissions.value === undefined || permissions.value.includes(scope);
  }

  function contentSourceOf(id: string) {
    return sources.value.find((item) => item.id === id);
  }

  function pipelineOf(id: string) {
    return pipelines.value.find((item) => item.id === id);
  }

  function runsOf(pipelineId: string) {
    return runs.value.filter((run) => run.pipelineId === pipelineId);
  }

  /** The sections a source's adapter lists, on a runtime that enforces them. */
  function sectionsOf(contentSourceId: string) {
    return contentSourceSections(capabilities.value[contentSourceId]);
  }

  /** Whether a source's adapter is configured here and can capture. */
  function canCapture(contentSourceId: string) {
    const metadata = capabilities.value[contentSourceId];
    return (
      metadata?.configuration.readinessType === ContentSourceReadinessType.Ready &&
      metadata.workTypes.includes(WorkType.Capture)
    );
  }

  /** The source as the Sources area shows it: sections, last collection and health. */
  function overviewOf(contentSourceId: string) {
    return overviews.value.find((item) => item.contentSourceId === contentSourceId);
  }

  function publisherOf(contentPublisherId?: string) {
    return contentPublisherId ? publishers.value.find((item) => item.id === contentPublisherId) : undefined;
  }

  /** A source's name: the overview's, else the registry's. */
  function sourceName(contentSourceId: string) {
    const source = contentSourceOf(contentSourceId);
    return overviewOf(contentSourceId)?.name ?? source?.name ?? 'Source';
  }

  /** The adapter section a URL belongs to, if any. */
  function adapterSectionOf(contentSourceId: string, url?: string): ContentSourceSection | undefined {
    return url ? sectionsOf(contentSourceId).find((section) => sameSection(url, section.url)) : undefined;
  }

  /** The adapter section a pipeline follows, if its address matches one. */
  function adapterOf(pipelineId: string) {
    const pipeline = pipelineOf(pipelineId);
    const owner = overviews.value.find((item) => item.sections.some((row) => row.pipelineId === pipelineId));
    const section = owner?.sections.find((item) => item.pipelineId === pipelineId);
    const contentSourceId = pipeline?.contentSourceId ?? owner?.contentSourceId;
    const url = pipeline?.scope.url ?? section?.url;
    return { pipeline, section, url, adapter: contentSourceId ? adapterSectionOf(contentSourceId, url) : undefined };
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

  /** Reports a failure once: a danger notice on the host's feedback bus, else the session's own message. */
  function report(error: ApiFailure, title?: string) {
    if (error.code === CancelledCode) return;
    const reason = failureText(error);
    if (!options.feedback) failure.value = reason;
    // The host of a managed sign-in answers its expiry with its own message.
    else if (!connectionManaged.value || error.status !== HttpStatus.Unauthorized)
      options.feedback.notify({
        tone: NoticeTone.Danger,
        ...(title ? { title, description: reason } : { title: reason }),
      });
  }

  /** Reports each watched run that ended failed or interrupted once, and forgets the ended or missing ones. */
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
      const title = `${sourceName(watched.contentSourceId)} collection failed`;
      const problem = runProblem(run);
      const description = problem ? problem.sentence || problem.label : undefined;
      if (options.feedback)
        options.feedback.notify({ tone: NoticeTone.Danger, title, ...(description ? { description } : {}) });
      else failure.value = title;
    }
  }

  /** Loads the visible registry; a refused key or sign-in drops the client, another failure keeps it for a retry. */
  async function initialize() {
    const api = client.value;
    if (!api) return;
    const controller = new AbortController();
    action?.abort();
    action = controller;
    connecting.value = true;
    pending.value = true;
    pool.close();
    try {
      const result = await api.listContentSources(timed(controller.signal));
      if (controller.signal.aborted) return;
      if (!result.ok) {
        const refused = isRefused(result.failure);
        failure.value = failureText(result.failure);
        connectFailed.value = !refused;
        if (refused) {
          client.value = null;
          clearConnection();
        }
        return;
      }
      // The catalog is the operator's read, so a key the server answers it to operates SCFD.
      if (options.client === undefined && options.isOperator === undefined) {
        const catalogRead = await api.listContentSourceCatalog(timed(controller.signal));
        if (controller.signal.aborted) return;
        // A 500 is past the server's access check, so it too says operator; another unread catalog says nothing.
        const isBroken = !catalogRead.ok && catalogRead.failure.status === HttpStatus.InternalServerError;
        if (!catalogRead.ok && !isBroken && !isRefused(catalogRead.failure)) {
          failure.value = failureText(catalogRead.failure);
          connectFailed.value = true;
          return;
        }
        isOperatorKey.value = catalogRead.ok || isBroken;
      }
      connectFailed.value = false;
      failure.value = null;
      refreshFailed = false;
      focusedPipelineId.value = '';
      // The pool starts its own refresh; the session shows while that data arrives.
      pool.open(api);
    } finally {
      if (!controller.signal.aborted) {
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
      options.connectionStorage?.setItem(ConnectionKey, JSON.stringify({ apiKey: connectedApiKey }));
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

  async function connectWithKey(apiKey: string) {
    const current = createScfdClient({ apiKey });
    client.value = current;
    await initialize();
    if (disposed || client.value !== current) return;
    connectedApiKey = apiKey;
    saveConnection();
  }

  function restoreConnection() {
    if (options.connectionManaged || !options.connectionStorage) return;
    try {
      const stored = options.connectionStorage.getItem(ConnectionKey);
      if (!stored) return;
      const session = JSON.parse(stored) as { apiKey?: unknown } | null;
      if (typeof session?.apiKey === 'string' && session.apiKey.trim()) {
        void connectWithKey(session.apiKey);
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
    action?.abort();
    pool.close();
    client.value = null;
    connectFailed.value = false;
    notice.value = null;
    failure.value = null;
    connecting.value = false;
    pending.value = false;
    watchedRuns.clear();
    isStageUnread.value = false;
    isOperatorKey.value = false;
  }

  /** One write at a time, ended once the pool read it back; nothing when another runs or the connection closed. */
  async function write<T>(
    operation: (api: ScfdClient, signal: AbortSignal) => Promise<Result<T, ApiFailure>>,
    answered: (result: Result<T, ApiFailure>, isUnanswered: boolean) => void,
  ): Promise<Result<T, ApiFailure> | undefined> {
    if (!client.value || pending.value) return undefined;
    const api = client.value;
    const controller = new AbortController();
    action?.abort();
    action = controller;
    pending.value = true;
    failure.value = null;
    notice.value = null;
    try {
      const deadline = writeDeadline();
      const answer = await operation(api, AbortSignal.any([controller.signal, deadline]));
      if (controller.signal.aborted) return undefined;
      const isUnanswered = !answer.ok && isUnansweredWrite(answer.failure, deadline);
      const result = isUnanswered ? ResultExtensions.fail(UnansweredWrite) : answer;
      answered(result, isUnanswered);
      // The next edit is built from the pool; a multi-request action or a lost answer may also have changed the server.
      await pool.refresh();
      return result;
    } finally {
      if (!controller.signal.aborted) pending.value = false;
    }
  }

  /** Runs one explicit mutation, never twice on repeat clicks; resolves `true` on success; `quiet` sends no notice. */
  async function mutate<T>(
    operation: (api: ScfdClient, signal: AbortSignal) => Promise<Result<T, ApiFailure>>,
    success: string | (() => string | undefined),
    { quiet = false, onFailure, onUnanswered }: ActionOptions = {},
  ): Promise<boolean> {
    const result = await write(operation, (answer, isUnanswered) => {
      if (!answer.ok) {
        // No answer is no refusal: the console says it even for a quiet caller, which must not show a failed action.
        if (isUnanswered) onUnanswered?.();
        else onFailure?.(failureText(answer.failure));
        if (!quiet || isUnanswered) report(answer.failure);
        return;
      }
      const said = typeof success === 'function' ? success() : success;
      if (quiet || !said) {
        // The caller shows the change inline.
      } else if (options.feedback) options.feedback.notify({ tone: NoticeTone.Success, title: said });
      else notice.value = said;
    });
    return result?.ok === true;
  }

  /** Writes a stage's settings or run for a panel that shows the outcome inline; no answer carries the pipeline. */
  function writeStage<T>(operation: (api: ScfdClient, signal: AbortSignal) => Promise<Result<T, ApiFailure>>) {
    return write(operation, () => {
      isStageUnread.value = true;
    });
  }

  /** Whether schedules may be written back: that would undo an unread stage change, so it is read again instead. */
  function canWriteSchedules() {
    if (!isStageUnread.value) return true;
    report(UnreadStageChange);
    void pool.refresh();
    return false;
  }

  function registerTenant(name: string) {
    const slug = slugOf(name);
    return mutate(async (api, signal) => {
      if (!slug)
        return ResultExtensions.fail(
          ApiFailureFactory.create('validation', undefined, { detail: 'Use a name with Latin letters or digits.' }),
        );
      const result = await api.registerTenant({ slug, name }, signal);
      if (result.ok && !signal.aborted) tenants.value = [...tenants.value, result.value];
      return result;
    }, 'Subscriber registered.');
  }

  /** Keeps the pipeline a write answered with, so the next edit builds on it. @internal */
  function keep(result: Result<PipelineModel, ApiFailure>, signal: AbortSignal) {
    if (result.ok && !signal.aborted) pool.keepPipeline(result.value);
    return result;
  }

  /** Declares a pipeline from a source and one of its sections; resolves the new pipeline, or nothing on failure. */
  async function declarePipeline(draft: PipelineDraft): Promise<PipelineModel | undefined> {
    if (!canCapture(draft.contentSourceId)) return undefined;
    let created: PipelineModel | undefined;
    await mutate(async (api, signal) => {
      const result = await api.declarePipeline(
        {
          contentSourceId: draft.contentSourceId,
          name: draft.name?.trim() || undefined,
          scope: draft.sectionUrl
            ? { url: draft.sectionUrl, isRestrictedToPath: draft.isRestrictedToPath ?? true }
            : {},
          isPinned: true,
          aiModeType: 'off',
          schedules: [
            {
              type: WorkType.Capture,
              modeType: ScheduleModeType.Interval,
              every: `PT${draft.everyMinutes}M`,
              isEnabled: draft.scheduleEnabled,
              timeZone: DefaultTimeZone,
            },
          ],
        },
        signal,
      );
      if (result.ok && !signal.aborted) created = result.value;
      return keep(result, signal);
    }, 'Section turned on.');
    return created;
  }

  function savePipeline(id: string, update: PipelineUpdate) {
    if (!canWriteSchedules()) return Promise.resolve(false);
    return mutate(async (api, signal) => keep(await api.updatePipeline(id, update, signal), signal), 'Section saved.');
  }

  /** Saves a custom URL as a pinned pipeline without starting or scheduling a collection. */
  async function declareCustomPipeline(contentSourceId: string, url: string, limits: PipelineUpdate['limits']) {
    if (!canOperate.value || !can(ScfdScopeConstants.pipelinesManage)) return undefined;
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
          contentSourceId,
          name: name.slice(0, 200),
          scope: { url: profileUrl, isRestrictedToPath: false, parameters: {} },
          limits,
          isPinned: true,
          aiModeType: 'off',
          schedules: [],
        },
        signal,
      );
      if (result.ok && !signal.aborted) created = result.value;
      return keep(result, signal);
    }, 'Profile saved. No collection is scheduled.');
    return created;
  }

  /** Changes run bounds without changing the saved identity, scope or schedules. */
  function savePipelineLimits(id: string, limits: NonNullable<PipelineUpdate['limits']>) {
    const pipeline = pipelineOf(id);
    if (!pipeline || !canOperate.value || !can(ScfdScopeConstants.pipelinesManage)) return Promise.resolve(false);
    return savePipeline(id, { ...updateOf(pipeline), limits });
  }

  function startRun(pipelineId: string, kind: WorkType = WorkType.Capture) {
    return mutate((api, signal) => api.startRun(pipelineId, kind, signal), 'Collection queued.');
  }

  function setPipelinePaused(id: string, paused: boolean) {
    return mutate(
      async (api, signal) => keep(await api.setPipelinePaused(id, paused, signal), signal),
      'Section updated.',
    );
  }

  /** A pipeline's saved schedules as an update writes them back. @internal */
  function scheduleRows(pipeline: PipelineModel): Omit<ScheduleModel, 'id' | 'nextDueAtUtc'>[] {
    return pipeline.schedules.map(({ type, modeType, every, maxEvery, cron, timeZone, window, isEnabled, stage }) => ({
      type,
      modeType,
      timeZone,
      isEnabled,
      ...(every ? { every } : {}),
      ...(maxEvery ? { maxEvery } : {}),
      ...(cron ? { cron } : {}),
      ...(window ? { window } : {}),
      ...(stage ? { stage } : {}),
    }));
  }

  /** Turns one kind's schedule on or off; `every` also makes it a fixed interval, else its rhythm stays. @internal */
  function withSchedule(rows: ReturnType<typeof scheduleRows>, type: WorkType, isEnabled: boolean, every?: string) {
    const current = rows.find((row) => row.type === type);
    if (!every) return rows.map((row) => (row === current ? { ...row, isEnabled } : row));
    // The server refuses an interval that carries a cron expression; a longest interval belongs to an adaptive one.
    const interval = {
      type,
      modeType: ScheduleModeType.Interval,
      every,
      isEnabled,
      timeZone: current?.timeZone ?? DefaultTimeZone,
      ...(current?.window ? { window: current.window } : {}),
      ...(current?.stage ? { stage: current.stage } : {}),
    };
    return current ? rows.map((row) => (row === current ? interval : row)) : [...rows, interval];
  }

  /** The update that keeps a pipeline as saved; a change edits its rows. @internal */
  function updateOf(pipeline: PipelineModel, schedules = scheduleRows(pipeline)): PipelineUpdate {
    return {
      ...(pipeline.name ? { name: pipeline.name } : {}),
      scope: pipeline.scope,
      schedules,
    };
  }

  /** Turns a section's collecting on or off; on, a section nobody collects gets its own pipeline from its URL. */
  async function setSectionCollecting(
    contentSourceId: string,
    section: ContentSourceSection,
    on: boolean,
  ): Promise<boolean> {
    const existing = pipelines.value.find(
      (pipeline) =>
        pipeline.contentSourceId === contentSourceId &&
        !!pipeline.scope.url &&
        sameSection(pipeline.scope.url, section.url),
    );
    if (!existing) {
      if (!on) return true;
      const created = await declarePipeline({
        contentSourceId,
        name: `${sourceName(contentSourceId)} · ${section.label}`,
        sectionUrl: section.url,
        isRestrictedToPath: section.isRestrictedToPath ?? true,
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
    if (!existing || !canWriteSchedules()) return Promise.resolve(false);
    const capture = existing.schedules.find((row) => row.type === WorkType.Capture);
    const hasRhythm = capture !== undefined && capture.modeType !== ScheduleModeType.Manual;
    const rows = withSchedule(
      scheduleRows(existing),
      WorkType.Capture,
      on,
      on && !hasRhythm ? DefaultCaptureEvery : undefined,
    );
    return mutate(
      async (api, signal) => {
        const saved = keep(await api.updatePipeline(existing.id, updateOf(existing, rows), signal), signal);
        if (!saved.ok || !on || existing.status !== PipelineStatus.Paused) return saved;
        return keep(await api.setPipelinePaused(existing.id, false, signal), signal);
      },
      on ? `${label} is collected.` : `${label} is no longer collected.`,
    );
  }

  /** Changes how often a section is collected and checked, and where it stops. */
  function saveSectionSchedule(pipelineId: string, scheduleUpdate: SectionScheduleUpdate) {
    const pipeline = pipelineOf(pipelineId);
    if (!pipeline || !canWriteSchedules()) return Promise.resolve(false);
    let rows = scheduleRows(pipeline);
    if (scheduleUpdate.everyHours !== undefined) {
      const capture = rows.find((row) => row.type === WorkType.Capture);
      rows = withSchedule(rows, WorkType.Capture, capture?.isEnabled ?? true, `PT${scheduleUpdate.everyHours}H`);
    }
    if (scheduleUpdate.check !== undefined)
      rows = withSchedule(
        rows,
        WorkType.Check,
        scheduleUpdate.check !== CheckChoice.Off,
        scheduleUpdate.check === CheckChoice.Off ? undefined : CheckEvery[scheduleUpdate.check],
      );
    const update: PipelineUpdate = {
      ...updateOf(pipeline, rows),
      ...(scheduleUpdate.maxPages !== undefined ? { limits: { maxPages: scheduleUpdate.maxPages } } : {}),
    };
    return mutate(
      async (api, signal) => keep(await api.updatePipeline(pipelineId, update, signal), signal),
      `${sectionLabel(pipelineId)} saved.`,
    );
  }

  /** Queues the configured entry stage for each enabled section, including legacy capture. */
  function collectNow(contentSourceId: string, options?: ActionOptions) {
    const source = contentSourceOf(contentSourceId);
    if (source && source.status !== ContentSourceStatus.Active) return Promise.resolve(false);
    const sections = overviewOf(contentSourceId)
      ?.sections.filter((section) => !section.isPaused && (section.postFollowUpCaptureType || section.isCollecting))
      .map((item) => ({ id: item.pipelineId, kind: item.postFollowUpCaptureType ?? WorkType.Capture }));
    if (!sections?.length) return Promise.resolve(false);
    return mutate(
      async (api, signal) => {
        let last: Result<RunModel, ApiFailure> | undefined;
        for (const section of sections) {
          last = await api.startRun(section.id, section.kind, signal);
          if (!last.ok) return last;
          watchedRuns.set(last.value.id, { contentSourceId });
        }
        return last!;
      },
      sections.length === 1 ? 'Source run queued.' : `${sections.length} source runs queued.`,
      options,
    );
  }

  /** Cancels each active run of a source's sections as one action; resolves `true` once all stopped. */
  function stopContentSourceRuns(contentSourceId: string, options?: ActionOptions) {
    const ids = pipelines.value
      .filter((pipeline) => pipeline.contentSourceId === contentSourceId)
      .flatMap((pipeline) => runsOf(pipeline.id))
      .filter(isActiveRun)
      .map((run) => run.id);
    const last = overviewOf(contentSourceId)?.lastPostFollowUpCapture;
    if (last && isActiveRun(last) && !runs.value.some((run) => run.id === last.runId)) ids.push(last.runId);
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

  /** Turns a catalog entry on or off for this instance; a `new` entry is set up first. Resolves `true` on success. */
  async function setCatalogContentSourceTurnedOn(key: string, isTurnedOn: boolean, name?: string) {
    const label = name ?? catalog.value.find((entry) => entry.key === key)?.name ?? key;
    const done = await mutate(
      async (api, signal) => {
        const result = await api.setCatalogContentSourceTurnedOn(key, isTurnedOn, signal);
        if (result.ok && !signal.aborted)
          catalog.value = catalog.value.map((entry) => (entry.key === key ? result.value : entry));
        return result;
      },
      isTurnedOn ? `${label} is turned on.` : `${label} is turned off.`,
    );
    await pool.refreshCatalog();
    return done;
  }

  /** Sets the gap between two page reads of a source. */
  function setReadingPace(contentSourceId: string, minDelayMs: number) {
    return mutate(
      (api, signal) => api.setContentSourceReading(contentSourceId, { minDelayMs }, signal),
      `Reading pace saved: a page every ${minDelayMs / 1000} s.`,
    );
  }

  /** Runs one tab read with the open client; it fails without one, and times out when it hangs. @internal */
  function readWith<T>(
    signal: AbortSignal | undefined,
    read: (api: ScfdClient, signal: AbortSignal) => Promise<Result<T, ApiFailure>> | undefined,
  ): Promise<Result<T, ApiFailure>> {
    const reading = client.value ? read(client.value, timed(signal)) : undefined;
    return reading ?? Promise.resolve(ResultExtensions.fail(ApiFailureFactory.create('transport')));
  }

  /** Reads one page of a source's posts. */
  function queryContentSourcePosts(contentSourceId: string, query: ContentSourcePostQuery, signal?: AbortSignal) {
    return readWith(signal, (api, reading) => api.queryContentSourcePosts(contentSourceId, query, reading));
  }

  /** Reads one page of a source's processed posts. */
  function queryContentSourceProcessed(
    contentSourceId: string,
    query: ContentSourceProcessedQuery,
    signal?: AbortSignal,
  ) {
    return readWith(signal, (api, reading) => api.queryContentSourceProcessed(contentSourceId, query, reading));
  }

  /** Reads one processed post in full: its tags, extraction with quotes, and each AI pass. */
  function readContentSourceProcessedPost(contentSourceId: string, postId: string, signal?: AbortSignal) {
    return readWith(signal, (api, reading) => api.getContentSourceProcessedPost(contentSourceId, postId, reading));
  }

  /** Searches the pool's subjects. */
  function searchSubjects(query: SubjectSearchQuery, signal?: AbortSignal) {
    return readWith(signal, (api, reading) => api.subjects.search(query, reading));
  }

  /** Reads one subject of the pool with its occurrences by year. */
  function readSubject(subjectId: string, signal?: AbortSignal) {
    return readWith(signal, (api, reading) => api.subjects.get(subjectId, reading));
  }

  /** Reads one page of a subject's posts. */
  function readSubjectPosts(subjectId: string, query: SubjectPostsQuery, signal?: AbortSignal) {
    return readWith(signal, (api, reading) => api.subjects.posts(subjectId, query, reading));
  }

  /** Reads the pool's occurrences in a window. */
  function readSubjectCalendar(query: SubjectCalendarQuery, signal?: AbortSignal) {
    return readWith(signal, (api, reading) => api.subjects.calendar(query, reading));
  }

  /** Reads a post's facts and revisions together; revisions that could not be read stay undefined. */
  function readPost(postId: string, signal?: AbortSignal): Promise<Result<PostDetails, ApiFailure>> {
    return readWith(signal, async (api, reading) => {
      const [post, revisions] = await Promise.all([
        api.getPost(postId, reading),
        api.listPostRevisions(postId, reading),
      ]);
      if (!post.ok) return post;
      return ResultExtensions.ok({ post: post.value, revisions: revisions.ok ? revisions.value : undefined });
    });
  }

  /** Reads derived output for the post's captures from this source. */
  function readPostProcessing(contentSourceId: string, postId: string, signal?: AbortSignal) {
    return readWith(signal, (api, reading) => api.listPostProcessing(postId, reading, contentSourceId));
  }

  function subscribe(draft: SubscriptionDraft) {
    const tag = draft.tag?.trim();
    return mutate(
      (api, signal) =>
        api.subscribe(
          {
            tenantId: draft.tenantId,
            pipelineId: draft.pipelineId,
            schema: 'wod.event.v1',
            ...(tag ? { filterKey: `tag:${tag}` } : {}),
          },
          signal,
        ),
      'Subscription created.',
    );
  }

  onMounted(() => {
    if (client.value) void initialize();
    else restoreConnection();
  });

  onScopeDispose(() => {
    disposed = true;
    action?.abort();
    pool.close();
  });

  return {
    client: shallowReadonly(client),
    connecting: shallowReadonly(connecting),
    connectFailed: shallowReadonly(connectFailed),
    connected,
    connectionManaged,
    hasConnectionStorage: computed(() => options.connectionStorage !== undefined),
    pending: shallowReadonly(pending),
    failure,
    notice,
    focusedPipelineId,
    tenants: shallowReadonly(tenants),
    tenantState: shallowReadonly(pool.tenants.state),
    contentSources: shallowReadonly(sources),
    contentSourceListState: shallowReadonly(pool.sources.state),
    pipelines: shallowReadonly(pipelines),
    pipelineState: shallowReadonly(pool.pipelines.state),
    runs,
    overviews: shallowReadonly(overviews),
    overviewState: shallowReadonly(pool.overviews.state),
    publishers: shallowReadonly(publishers),
    publisherState: shallowReadonly(pool.publishers.state),
    catalog: shallowReadonly(catalog),
    catalogState: shallowReadonly(pool.catalog.state),
    availableCount,
    subscriptions: shallowReadonly(pool.subscriptions.data),
    subscriptionState: shallowReadonly(pool.subscriptions.state),
    capabilities: shallowReadonly(capabilities),
    capabilityErrors: shallowReadonly(pool.capabilityErrors),
    localWorkerEnabled,
    navigation: computed(() => options.navigation),
    canOperate,
    can,
    arePermissionsKnown,
    canCapture,
    contentSourceOf,
    pipelineOf,
    runsOf,
    runsState: shallowReadonly(pool.runsState),
    retryRuns: pool.retryRuns,
    /** Reports a failed tab read; the caller asks once per failure episode. */
    reportReadFailure: (title: string, error: ApiFailure) => report(error, title),
    retryCapabilities: pool.retryCapabilities,
    sectionsOf,
    overviewOf,
    publisherOf,
    sourceName,
    sectionLabel,
    sectionParts,
    pipelineLabel,
    refresh: pool.refresh,
    loadCatalog: pool.loadCatalog,
    refreshCatalog: pool.refreshCatalog,
    connect,
    retryConnect,
    disconnect,
    registerTenant,
    declareCustomPipeline,
    savePipelineLimits,
    startRun,
    setPipelinePaused,
    subscribe,
    setSectionCollecting,
    setPipelineCollecting,
    saveSectionSchedule,
    writeStage,
    collectNow,
    stopContentSourceRuns,
    setCatalogContentSourceTurnedOn,
    setReadingPace,
    queryContentSourcePosts,
    readPost,
    readPostProcessing,
    queryContentSourceProcessed,
    readContentSourceProcessedPost,
    pageTitle,
    searchSubjects,
    readSubject,
    readSubjectPosts,
    readSubjectCalendar,
  };
}

/** One console session: the connection, the pool's data and its actions. */
export type ScfdConsole = ReturnType<typeof createScfdConsole>;

export const ScfdConsoleKey: InjectionKey<ScfdConsole> = Symbol('scfd.console');

/** Shares a console session with every panel below the calling component. */
export function provideScfdConsole(session: ScfdConsole) {
  provide(ScfdConsoleKey, session);
  provide(ConsoleRouterKey, session.navigation.value?.router);
}

/** Reads the console session a `ScfdConsoleProvider` shares. */
export function useScfdConsole(): ScfdConsole {
  const session = inject(ScfdConsoleKey, null);
  if (!session) throw new Error('SCFD console panels need a ScfdConsoleProvider above them.');
  return session;
}
