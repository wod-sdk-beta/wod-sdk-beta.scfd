import {
  computed,
  inject,
  onMounted,
  onScopeDispose,
  provide,
  shallowReadonly,
  shallowRef,
  watch,
  type InjectionKey,
} from 'vue';
import type { FeedbackBus } from '@wod-sdk-beta/fe/feedback';
import type { ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { ScfdScopeConstants } from '../../contracts';
import type { PipelineStageKind } from '../../contracts/PipelineStagesModel';
import type { ScfdClient } from '../../kit';
import { createAccessStore } from './AccessStore';
import { createActionStore } from './ActionStore';
import { createConnectionStore } from './ConnectionStore';
import { createConsoleClientRead } from './ConsoleClientRead';
import { consoleLanguage, consoleTexts } from './ConsoleLanguage';
import { createConsolePool } from './ConsolePool';
import { createContentSourcesStore } from './ContentSourcesStore';
import type { ContentSourceTab } from './ContentSourceTab';
import { createPipelinesStore } from './PipelinesStore';
import type { PipelineTab } from './PipelineTab';
import type { PlaceKind } from './PlaceKind';
import { createPostsStore } from './PostsStore';
import { createRunsStore } from './RunsStore';
import { createSubjectsStore } from './SubjectsStore';
import { createSubscribersStore } from './SubscribersStore';
import { ConsoleRouterKey, type ConsoleRouter } from './UseConsoleAddress';

export type { PipelineTab, ContentSourceTab };
export type { ActionOptions } from './ActionStore';
export type { SectionCheck, SectionScheduleUpdate } from './PipelinesStore';
export type { PostDetails } from './PostsStore';
export type { SubscriptionDraft } from './SubscribersStore';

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
      /** The stage the run history of Logs and of a run's page keeps to (`?stage=`); other tabs ignore it. */
      readonly filter?: string;
      /** The runs the canvas shows in place of the latest, one per stage at most (`?run=`); other tabs ignore them. */
      readonly canvasRuns?: readonly string[];
    }
  | { readonly kind: typeof PlaceKind.Subjects }
  | { readonly kind: typeof PlaceKind.Subject; readonly id: string }
  | { readonly kind: typeof PlaceKind.Subscribers; readonly section?: string }
  | { readonly kind: typeof PlaceKind.Access };

/** How a place is opened. */
export interface PlaceOpening {
  /** Whether the place takes the open one's step in the history, so Back skips an address that only leads on. */
  readonly isReplacing?: boolean;
}

/** Lets panels link to places: the host app resolves each place to its own route. */
export interface ConsoleNavigation {
  /** The place's address, for the link's `href`. */
  href(place: ConsolePlace): string;
  /** Opens the place in the app, without reloading the page. */
  go(place: ConsolePlace, opening?: PlaceOpening): void;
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
  /** How often the pool refreshes while the tab is visible and no run feed is connected. Default 5 seconds. */
  readonly refreshIntervalMs?: number;
}

/** Creates the console's shared session: its connection, the pool and a store per area; call it from setup. */
export function createScfdConsole(options: ScfdConsoleOptions) {
  const client = shallowRef<ScfdClient | null>(options.client ?? null);
  /** What the open page names its last crumb, such as a processed post's title; the host's trail reads it. */
  const pageTitle = shallowRef<string>();
  let hasRefreshFailed = false;

  const access = createAccessStore(options);
  const pool = createConsolePool({
    canReadCatalog: () => access.canOperate.value,
    canReadRuns: () => access.can(ScfdScopeConstants.pipelinesRead),
    refreshIntervalMs: options.refreshIntervalMs,
    onRefreshed(error) {
      // A failing refresh reports once, until one succeeds.
      if (error && !hasRefreshFailed) actions.report(error, consoleTexts().shared.workspaceNotRefreshed);
      hasRefreshFailed = error !== undefined;
      pipelines.noteRead();
      runs.reportWatchedRuns();
    },
  });
  const actions = createActionStore(options, client, pool.refresh);
  const contentSources = createContentSourcesStore(pool, actions);
  const pipelines = createPipelinesStore(pool, access, actions, contentSources);
  const runs = createRunsStore(options, pool, actions, contentSources);
  const subscribers = createSubscribersStore(pool, actions);
  const read = createConsoleClientRead(client);
  const posts = createPostsStore(read);
  const subjects = createSubjectsStore(read);
  const connection = createConnectionStore(options, {
    client,
    access,
    actions,
    pool,
    onConnected() {
      hasRefreshFailed = false;
      pipelines.focusedPipelineId.value = '';
    },
    onDisconnected() {
      runs.reset();
      pipelines.reset();
      access.reset();
    },
  });

  // The server words its answers by the language they were asked in.
  watch(consoleLanguage, pool.readAgain);
  onMounted(connection.start);
  onScopeDispose(connection.dispose);

  return {
    client: shallowReadonly(client),
    connecting: shallowReadonly(connection.connecting),
    connectFailed: shallowReadonly(connection.connectFailed),
    connected: connection.connected,
    connectionManaged: computed(() => options.connectionManaged === true),
    hasConnectionStorage: computed(() => options.connectionStorage !== undefined),
    connect: connection.connect,
    retryConnect: connection.retryConnect,
    disconnect: connection.disconnect,
    localWorkerEnabled: computed(() => options.localWorkerEnabled),
    navigation: computed(() => options.navigation),
    pageTitle,

    canOperate: access.canOperate,
    can: access.can,
    arePermissionsKnown: access.arePermissionsKnown,

    pending: shallowReadonly(actions.pending),
    failure: actions.failure,
    notice: actions.notice,
    /** Reports a failed tab read; the caller asks once per failure episode. */
    reportReadFailure: (title: string, error: ApiFailure) => actions.report(error, title),
    refresh: pool.refresh,

    contentSources: shallowReadonly(pool.sources.data),
    contentSourceListState: shallowReadonly(pool.sources.state),
    overviews: shallowReadonly(pool.overviews.data),
    overviewState: shallowReadonly(pool.overviews.state),
    publishers: shallowReadonly(pool.publishers.data),
    publisherState: shallowReadonly(pool.publishers.state),
    catalog: shallowReadonly(pool.catalog.data),
    catalogState: shallowReadonly(pool.catalog.state),
    loadCatalog: pool.loadCatalog,
    refreshCatalog: pool.refreshCatalog,
    capabilities: shallowReadonly(pool.capabilities),
    capabilityErrors: shallowReadonly(pool.capabilityErrors),
    openCapabilities: pool.openCapabilities,
    retryCapabilities: pool.retryCapabilities,
    availableCount: contentSources.availableCount,
    contentSourceOf: contentSources.contentSourceOf,
    overviewOf: contentSources.overviewOf,
    publisherOf: contentSources.publisherOf,
    sourceName: contentSources.sourceName,
    sectionsOf: contentSources.sectionsOf,
    canCapture: contentSources.canCapture,
    setCatalogContentSourceTurnedOn: contentSources.setCatalogContentSourceTurnedOn,
    setReadingPace: contentSources.setReadingPace,

    pipelines: shallowReadonly(pool.pipelines.data),
    pipelineState: shallowReadonly(pool.pipelines.state),
    focusedPipelineId: pipelines.focusedPipelineId,
    pipelineOf: pipelines.pipelineOf,
    sectionLabel: pipelines.sectionLabel,
    sectionParts: pipelines.sectionParts,
    pipelineLabel: pipelines.pipelineLabel,
    writeStage: pipelines.writeStage,
    declareCustomPipeline: pipelines.declareCustomPipeline,
    savePipelineLimits: pipelines.savePipelineLimits,
    setPipelinePaused: pipelines.setPipelinePaused,
    setSectionCollecting: pipelines.setSectionCollecting,
    setPipelineCollecting: pipelines.setPipelineCollecting,
    saveSectionSchedule: pipelines.saveSectionSchedule,

    runs: pool.runs,
    runsState: shallowReadonly(pool.runsState),
    isRunFeedLive: shallowReadonly(pool.isFeedLive),
    onRunChanged: pool.onRunChanged,
    retryRuns: pool.retryRuns,
    runsOf: runs.runsOf,
    startRun: runs.startRun,
    collectNow: runs.collectNow,
    stopRun: runs.stopRun,
    stopContentSourceRuns: runs.stopContentSourceRuns,

    tenants: shallowReadonly(pool.tenants.data),
    tenantState: shallowReadonly(pool.tenants.state),
    subscriptions: shallowReadonly(pool.subscriptions.data),
    subscriptionState: shallowReadonly(pool.subscriptions.state),
    readSubscriptions: pool.readSubscriptions,
    registerTenant: subscribers.registerTenant,
    subscribe: subscribers.subscribe,

    ...posts,
    ...subjects,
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
