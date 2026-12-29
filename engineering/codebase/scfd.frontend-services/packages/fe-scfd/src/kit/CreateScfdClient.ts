import { ApiFailureFactory, type ApiFailure } from '@wod-sdk-beta/fe/foundation/http';
import { ResultExtensions, type Result } from '@wod-sdk-beta/fe/foundation/results';
import {
  type CatalogContentSourceModel,
  type PipelineModel,
  type PipelineUpdate,
  type TenantModel,
  type RunModel,
  type HostHealthModel,
  type PostModel,
  type SubscriptionModel,
  type CursorPage,
  type DeliveryEvent,
  type ContentSourceCapabilitiesModel,
  type ContentSourceOverviewModel,
  type ContentPublisherDto,
  type SetReadingPaceRequest,
  type ContentSourceHealthModel,
  type ContentSourcePostModel,
  type ContentSourcePostPage,
  type ContentSourcePostQuery,
  type PostRevisionModel,
  type PostProcessingModel,
  type ContentSourceFilteredPage,
  type ContentSourceProcessedPage,
  type ContentSourceProcessedPostModel,
  type ContentSourceProcessedPostDetailsModel,
  type ContentSourceProcessedQuery,
  type ContentSourceRunPage,
  type ContentSourceRunQuery,
  type ContentSourceSummaryModel,
  RegistrationRouteConstants,
  CatalogStatus,
  CatalogType,
  WorkType,
  ContentSourceStageModeType,
  ContentSourceAttentionSeverityLevel,
  ContentSourceReadinessType,
} from '../contracts';
import { createSubjectsClient, cursorPage, type SubjectsClient } from './CreateSubjectsClient';
import {
  createRegistryClient,
  hasPipelineShape,
  type RegistryClient,
  type RegistryClientOptions,
} from './CreateRegistryClient';
import type { ScheduleModel } from '../contracts/PipelineModel';
import type {
  ContentSourceImagePolicyModel,
  ContentSourceImagePreset,
} from '../contracts/ContentSourceImagePolicyModel';
import {
  type DiscoveryStatus,
  type PipelineDiscoveryModel,
  type PipelineStageModel,
  type RunAttemptModel,
  type RunStepModel,
  PipelineStageKind,
} from '../contracts/PipelineStagesModel';
import { createApiClientOf } from './CreateApiClientOf';
import { createRunFeedClient } from './CreateRunFeedClient';
import type { RunFeedClient } from './RunFeedClient';

/** The service's routes with ids filled in and encoded; fixed ones come from `RegistrationRouteConstants`. @internal */
const ScfdRoute = {
  pipelinesDiscoveries: (id: string) => `${RegistrationRouteConstants.pipelines}/${encodeURIComponent(id)}/discoveries`,
  pipelinesItem: (id: string) => `${RegistrationRouteConstants.pipelines}/${encodeURIComponent(id)}`,
  pipelinesPause: (id: string) => `${RegistrationRouteConstants.pipelines}/${encodeURIComponent(id)}/pause`,
  pipelinesStages: (id: string) => `${RegistrationRouteConstants.pipelines}/${encodeURIComponent(id)}/stages`,
  postsItem: (postId: string) => `${RegistrationRouteConstants.posts}/${encodeURIComponent(postId)}`,
  postsProcessing: (postId: string) => `${RegistrationRouteConstants.posts}/${encodeURIComponent(postId)}/processing`,
  postsRevisions: (postId: string) => `${RegistrationRouteConstants.posts}/${encodeURIComponent(postId)}/revisions`,
  runsAudit: (id: string) => `${RegistrationRouteConstants.runs}/${encodeURIComponent(id)}/audit`,
  runsCancel: (id: string) => `${RegistrationRouteConstants.runs}/${encodeURIComponent(id)}/cancel`,
  runsItem: (id: string) => `${RegistrationRouteConstants.runs}/${encodeURIComponent(id)}`,
  runsSteps: (id: string) => `${RegistrationRouteConstants.runs}/${encodeURIComponent(id)}/steps`,
  contentSourcesAssetsItem: (contentSourceId: string, assetId: string) =>
    `${RegistrationRouteConstants.contentSources}/${encodeURIComponent(contentSourceId)}/assets/${encodeURIComponent(assetId)}`,
  contentSourcesCapabilities: (id: string) =>
    `${RegistrationRouteConstants.contentSources}/${encodeURIComponent(id)}/capabilities`,
  contentSourcesCatalogItem: (key: string) =>
    `${RegistrationRouteConstants.contentSources}/catalog/${encodeURIComponent(key)}`,
  contentSourcesPosts: (contentSourceId: string) =>
    `${RegistrationRouteConstants.contentSources}/${encodeURIComponent(contentSourceId)}/posts`,
  contentSourcesPostsQuery: (contentSourceId: string) =>
    `${RegistrationRouteConstants.contentSources}/${encodeURIComponent(contentSourceId)}/posts/query`,
  contentSourcesProcessedItem: (contentSourceId: string, postId: string) =>
    `${RegistrationRouteConstants.contentSources}/${encodeURIComponent(contentSourceId)}/processed/${encodeURIComponent(postId)}`,
  contentSourcesProcessedQuery: (contentSourceId: string) =>
    `${RegistrationRouteConstants.contentSources}/${encodeURIComponent(contentSourceId)}/processed/query`,
  contentSourcesReading: (contentSourceId: string) =>
    `${RegistrationRouteConstants.contentSources}/${encodeURIComponent(contentSourceId)}/reading`,
  contentSourcesRuns: (contentSourceId: string) =>
    `${RegistrationRouteConstants.contentSources}/${encodeURIComponent(contentSourceId)}/runs`,
  contentSourcesSummary: (contentSourceId: string) =>
    `${RegistrationRouteConstants.contentSources}/${encodeURIComponent(contentSourceId)}/summary`,
  subscriptionsEvents: (id: string) => `${RegistrationRouteConstants.subscriptions}/${encodeURIComponent(id)}/events`,
} as const;

/** The most posts a source read asks for when the caller names no limit (posts). @internal */
const DefaultContentSourcePostsLimit = 200;

/** Reads and configures the standalone Post Preview Capture, FollowUp Capture and Content Processing stages. */
export interface PipelineStagesClient {
  list(pipelineId: string, signal?: AbortSignal): Promise<Result<readonly PipelineStageModel[], ApiFailure>>;
  save(
    pipelineId: string,
    body: Omit<ScheduleModel, 'id' | 'nextDueAtUtc'>,
    signal?: AbortSignal,
  ): Promise<Result<boolean, ApiFailure>>;
  /** Lists a section's discoveries, the newest found first; a page's `next` reads the page after it. */
  discoveries(
    pipelineId: string,
    cursor: string | undefined,
    limit: number,
    status?: DiscoveryStatus,
    signal?: AbortSignal,
  ): Promise<Result<CursorPage<PipelineDiscoveryModel>, ApiFailure>>;
  run(runId: string, signal?: AbortSignal): Promise<Result<RunModel, ApiFailure>>;
  audit(
    runId: string,
    offset: number,
    limit: number,
    signal?: AbortSignal,
    isNewestFirst?: boolean,
  ): Promise<Result<readonly RunAttemptModel[], ApiFailure>>;
  /** Reads what each step of a run did over all its attempts, in the order the steps first started. */
  runSteps(runId: string, signal?: AbortSignal): Promise<Result<readonly RunStepModel[], ApiFailure>>;
}

/** Configures a console client. */
export interface ScfdClientOptions extends RegistryClientOptions {
  /** Replaces the hub's run feed; omitted, a client with its own `fetch` has none, as the hub cannot go through it. */
  readonly runFeed?: RunFeedClient;
}

/** Exposes console operations under the same contract for an embedded or remote SCFD. */
export interface ScfdClient extends RegistryClient {
  /** Tells of run changes as they happen; without it a console asks on a timer. */
  readonly runFeed?: RunFeedClient;
  readonly pipelineStages: PipelineStagesClient;
  /** Reads the subjects posts are about. */
  readonly subjects: SubjectsClient;
  /** Reads private source bytes with the same credentials and session lifetime as other API calls. */
  getContentSourceAsset(
    contentSourceId: string,
    assetId: string,
    signal?: AbortSignal,
    preset?: ContentSourceImagePreset,
  ): Promise<Result<Blob, ApiFailure>>;
  getContentSourceImagePolicy(signal?: AbortSignal): Promise<Result<ContentSourceImagePolicyModel, ApiFailure>>;
  saveContentSourceImagePolicy(
    postPresets: readonly ContentSourceImagePreset[],
    signal?: AbortSignal,
  ): Promise<Result<ContentSourceImagePolicyModel, ApiFailure>>;
  getContentSourceCapabilities(
    id: string,
    signal?: AbortSignal,
  ): Promise<Result<ContentSourceCapabilitiesModel, ApiFailure>>;
  listTenants(signal?: AbortSignal): Promise<Result<readonly TenantModel[], ApiFailure>>;
  registerTenant(body: { slug: string; name: string }, signal?: AbortSignal): Promise<Result<TenantModel, ApiFailure>>;
  declarePipeline(
    body: Readonly<Record<string, unknown>>,
    signal?: AbortSignal,
  ): Promise<Result<PipelineModel, ApiFailure>>;
  setPipelinePaused(id: string, paused: boolean, signal?: AbortSignal): Promise<Result<PipelineModel, ApiFailure>>;
  updatePipeline(id: string, body: PipelineUpdate, signal?: AbortSignal): Promise<Result<PipelineModel, ApiFailure>>;
  startRun(pipelineId: string, kind?: WorkType, signal?: AbortSignal): Promise<Result<RunModel, ApiFailure>>;
  cancelRun(id: string, signal?: AbortSignal): Promise<Result<RunModel, ApiFailure>>;
  /** Reads each named pipeline's newest runs, or every pipeline's when none is named; newest queued first. */
  listRuns(pipelineIds: readonly string[], signal?: AbortSignal): Promise<Result<readonly RunModel[], ApiFailure>>;
  /** Reads a source's runs, newest queued first, by keyset page; ISO 8601 bounds, `to` after `from`. */
  listContentSourceRuns(
    contentSourceId: string,
    query: ContentSourceRunQuery,
    signal?: AbortSignal,
  ): Promise<Result<ContentSourceRunPage, ApiFailure>>;
  /** Reads what a source's Overview shows: sections' stages, what needs the operator, and days of activity. */
  getContentSourceSummary(
    contentSourceId: string,
    signal?: AbortSignal,
  ): Promise<Result<ContentSourceSummaryModel, ApiFailure>>;
  listHosts(signal?: AbortSignal): Promise<Result<readonly HostHealthModel[], ApiFailure>>;
  listPosts(signal?: AbortSignal): Promise<Result<readonly PostModel[], ApiFailure>>;
  listSubscriptions(signal?: AbortSignal): Promise<Result<readonly SubscriptionModel[], ApiFailure>>;
  subscribe(
    body: {
      tenantId: string;
      pipelineId: string;
      schema?: string;
      filterKey?: string;
      context?: Readonly<Record<string, string>>;
    },
    signal?: AbortSignal,
  ): Promise<Result<SubscriptionModel, ApiFailure>>;
  pull(id: string, cursor?: string, signal?: AbortSignal): Promise<Result<CursorPage<DeliveryEvent>, ApiFailure>>;
  /** Reads every source of the pool with its sections, last collection, 14-day trend and health. */
  listContentSourceOverview(signal?: AbortSignal): Promise<Result<readonly ContentSourceOverviewModel[], ApiFailure>>;
  /** Reads the publishers the pool's sources are filed under. */
  listContentPublishers(signal?: AbortSignal): Promise<Result<readonly ContentPublisherDto[], ApiFailure>>;
  /** Reads every source the image registers with whether this instance turned it on; operators only. */
  listContentSourceCatalog(signal?: AbortSignal): Promise<Result<readonly CatalogContentSourceModel[], ApiFailure>>;
  /** Turns one catalog entry on or off; a `new` entry is set up first. Answers with the updated entry. */
  setCatalogContentSourceTurnedOn(
    key: string,
    isTurnedOn: boolean,
    signal?: AbortSignal,
  ): Promise<Result<CatalogContentSourceModel, ApiFailure>>;
  /** Sets the gap between two page reads of a source's host, from 1000 to 60000 ms. Returns the source's health. */
  setContentSourceReading(
    contentSourceId: string,
    body: SetReadingPaceRequest,
    signal?: AbortSignal,
  ): Promise<Result<ContentSourceHealthModel, ApiFailure>>;
  /** Reads a source's posts, newest first. */
  listContentSourcePosts(
    contentSourceId: string,
    limit?: number,
    signal?: AbortSignal,
  ): Promise<Result<readonly ContentSourcePostModel[], ApiFailure>>;
  /** Searches, filters and sorts saved posts before paging, with facets and counts over the whole source. */
  queryContentSourcePosts(
    contentSourceId: string,
    query: ContentSourcePostQuery,
    signal?: AbortSignal,
  ): Promise<Result<ContentSourcePostPage, ApiFailure>>;
  /** Reads one post with its links. */
  getPost(postId: string, signal?: AbortSignal): Promise<Result<PostModel, ApiFailure>>;
  /** Reads a post's revisions, newest first; empty for a post older than revision tracking. */
  listPostRevisions(postId: string, signal?: AbortSignal): Promise<Result<readonly PostRevisionModel[], ApiFailure>>;
  /** Searches, filters and sorts a source's processed posts; page sizes are in `ContentSourceProcessedLimits`. */
  queryContentSourceProcessed(
    contentSourceId: string,
    query: ContentSourceProcessedQuery,
    signal?: AbortSignal,
  ): Promise<Result<ContentSourceProcessedPage, ApiFailure>>;
  /** Reads one processed post in full: tags, extraction with its quotes, and each AI pass. */
  getContentSourceProcessedPost(
    contentSourceId: string,
    postId: string,
    signal?: AbortSignal,
  ): Promise<Result<ContentSourceProcessedPostDetailsModel, ApiFailure>>;
  /** Reads saved processing results of a post, optionally for one source. */
  listPostProcessing(
    postId: string,
    signal?: AbortSignal,
    contentSourceId?: string,
  ): Promise<Result<readonly PostProcessingModel[], ApiFailure>>;
}

/** Rejects a malformed object at the transport boundary. */
function object<T>(value: unknown): Result<T, ApiFailure> {
  return value !== null && typeof value === 'object' && !Array.isArray(value)
    ? ResultExtensions.ok(value as T)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Rejects a malformed list at the transport boundary. */
function list<T>(value: unknown): Result<readonly T[], ApiFailure> {
  return Array.isArray(value) && value.every((item) => item !== null && typeof item === 'object')
    ? ResultExtensions.ok(value as readonly T[])
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Whether a value is a plain object, not null or a list. */
function isRecord(value: unknown): value is Record<string, unknown> {
  return value !== null && typeof value === 'object' && !Array.isArray(value);
}

/** Rejects an object missing the fields `isShape` checks, at the transport boundary. */
function objectWhere<T>(isShape: (item: Record<string, unknown>) => boolean) {
  return (value: unknown): Result<T, ApiFailure> =>
    isRecord(value) && isShape(value)
      ? ResultExtensions.ok(value as T)
      : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Rejects a list whose items miss the fields `isShape` checks, at the transport boundary. */
function listWhere<T>(isShape: (item: Record<string, unknown>) => boolean) {
  return (value: unknown): Result<readonly T[], ApiFailure> =>
    Array.isArray(value) && value.every((item) => isRecord(item) && isShape(item))
      ? ResultExtensions.ok(value as readonly T[])
      : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Whether a post carries the `links` list the post page filters. */
function hasPostShape(post: Record<string, unknown>): boolean {
  return Array.isArray(post['links']);
}

/** Whether a run carries the `id`, `status` and `queuedAtUtc` the console keys, labels and sorts by. */
function hasRunShape(run: Record<string, unknown>): boolean {
  return typeof run['id'] === 'string' && typeof run['status'] === 'string' && typeof run['queuedAtUtc'] === 'string';
}

/** Accepts a list whose items carry the string field `key`. */
function keyed<T>(key: string) {
  return (value: unknown): Result<readonly T[], ApiFailure> =>
    Array.isArray(value) &&
    value.every(
      (item) => item !== null && typeof item === 'object' && typeof (item as Record<string, unknown>)[key] === 'string',
    )
      ? ResultExtensions.ok(value as readonly T[])
      : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates the overview's fields the Sources area reads before it draws a card. */
function contentSourceOverviews(value: unknown): Result<readonly ContentSourceOverviewModel[], ApiFailure> {
  const ok =
    Array.isArray(value) &&
    value.every((item) => {
      const row = item as Partial<ContentSourceOverviewModel> | null;
      return (
        row !== null &&
        typeof row === 'object' &&
        typeof row.contentSourceId === 'string' &&
        typeof row.name === 'string' &&
        typeof row.status === 'string' &&
        typeof row.isAvailable === 'boolean' &&
        Array.isArray(row.newPostsDaily) &&
        Array.isArray(row.sections) &&
        row.health !== null &&
        typeof row.health === 'object'
      );
    });
  return ok
    ? ResultExtensions.ok(value as readonly ContentSourceOverviewModel[])
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Whether a value is a catalog entry with the fields the Available page and the Settings confirm read. */
function isCatalogEntry(value: unknown): value is CatalogContentSourceModel {
  const row = value as Partial<CatalogContentSourceModel> | null;
  return (
    row !== null &&
    typeof row === 'object' &&
    typeof row.key === 'string' &&
    typeof row.name === 'string' &&
    (Object.values(CatalogStatus) as readonly unknown[]).includes(row.status) &&
    (Object.values(CatalogType) as readonly unknown[]).includes(row.type) &&
    typeof row.channels === 'number' &&
    Array.isArray(row.hosts) &&
    Array.isArray(row.contentSources)
  );
}

/** Validates the catalog list before the Available page draws an entry. */
function catalogEntries(value: unknown): Result<readonly CatalogContentSourceModel[], ApiFailure> {
  return Array.isArray(value) && value.every(isCatalogEntry)
    ? ResultExtensions.ok(value as readonly CatalogContentSourceModel[])
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates the entry a switch answers with. */
function catalogEntry(value: unknown): Result<CatalogContentSourceModel, ApiFailure> {
  return isCatalogEntry(value)
    ? ResultExtensions.ok(value)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates discovery before presentation uses the runtime's configuration fields. */
function contentSourceCapabilities(value: unknown): Result<ContentSourceCapabilitiesModel, ApiFailure> {
  if (!value || typeof value !== 'object' || Array.isArray(value))
    return ResultExtensions.fail(ApiFailureFactory.create('protocol'));
  const row = value as Partial<ContentSourceCapabilitiesModel>;
  const configuration = row.configuration;
  const kinds: readonly unknown[] = Object.values(WorkType);
  return typeof row.contentSourceId === 'string' &&
    Array.isArray(row.workTypes) &&
    row.workTypes.every((kind) => kinds.includes(kind)) &&
    configuration &&
    typeof configuration.displayName === 'string' &&
    (Object.values(ContentSourceReadinessType) as unknown[]).includes(configuration.readinessType) &&
    configuration.scopeSchema &&
    typeof configuration.scopeSchema === 'object' &&
    !Array.isArray(configuration.scopeSchema)
    ? ResultExtensions.ok(row as ContentSourceCapabilitiesModel)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates a general query's page: its items, counts and facets, before the filter bar reads them. */
function filteredPage<Item>(isItem: (item: unknown) => boolean) {
  return (value: unknown): Result<ContentSourceFilteredPage<Item>, ApiFailure> => {
    const page = value as Partial<ContentSourceFilteredPage<Item>> | null;
    const countOf = (value: unknown): value is number =>
      typeof value === 'number' && Number.isSafeInteger(value) && value >= 0;
    const valid =
      page &&
      Array.isArray(page.items) &&
      page.items.every(isItem) &&
      (page.nextCursor == null || typeof page.nextCursor === 'string') &&
      countOf(page.matched) &&
      countOf(page.total) &&
      Array.isArray(page.ignored) &&
      page.ignored.every((key) => typeof key === 'string') &&
      (page.defaultPageSize === undefined || (countOf(page.defaultPageSize) && page.defaultPageSize > 0)) &&
      (page.maxPageSize === undefined || countOf(page.maxPageSize)) &&
      Array.isArray(page.facets) &&
      page.facets.every(
        (facet) =>
          facet &&
          typeof facet.key === 'string' &&
          (facet.label === undefined || typeof facet.label === 'string') &&
          Array.isArray(facet.options) &&
          facet.options.every(
            (option: { value?: unknown; label?: unknown; count?: unknown }) =>
              option && typeof option.value === 'string' && typeof option.label === 'string' && countOf(option.count),
          ),
      );
    return valid
      ? ResultExtensions.ok(page as ContentSourceFilteredPage<Item>)
      : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
  };
}

/** Validates a posts query's page: each post keyed by `postId`. */
const postPage = filteredPage<ContentSourcePostModel>(
  (item) => item !== null && typeof item === 'object' && typeof (item as ContentSourcePostModel).postId === 'string',
);

/** Validates a processed page: each item with its title and tags, before a card reads them. */
const processedPage = filteredPage<ContentSourceProcessedPostModel>((value) => {
  const item = value as ContentSourceProcessedPostModel | null;
  return (
    item !== null &&
    typeof item === 'object' &&
    typeof item.postId === 'string' &&
    typeof item.title === 'string' &&
    item.tags !== null &&
    typeof item.tags === 'object' &&
    typeof item.tags.status === 'string' &&
    Array.isArray(item.tags.domains)
  );
});

/** Validates a processed post's details before the page reads them. */
function processedDetails(value: unknown): Result<ContentSourceProcessedPostDetailsModel, ApiFailure> {
  const details = value as Partial<ContentSourceProcessedPostDetailsModel> | null;
  const valid =
    details &&
    details.post !== null &&
    typeof details.post === 'object' &&
    typeof details.post.postId === 'string' &&
    typeof details.post.title === 'string' &&
    details.post.tags !== null &&
    typeof details.post.tags === 'object' &&
    Array.isArray(details.post.tags.domains) &&
    Array.isArray(details.evidence) &&
    Array.isArray(details.passes);
  return valid
    ? ResultExtensions.ok(details as ContentSourceProcessedPostDetailsModel)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Writes a source runs query as the route's query string, leaving out what the caller did not set. */
function contentSourceRunQuery(query: ContentSourceRunQuery): Record<string, string> {
  return Object.fromEntries(
    Object.entries({
      pipelineId: query.pipelineId,
      isAttentionNeeded: query.isAttentionNeeded === undefined ? undefined : String(query.isAttentionNeeded),
      from: query.from,
      to: query.to,
      pageToken: query.pageToken,
      pageSize: query.pageSize === undefined ? undefined : String(query.pageSize),
    }).filter((entry): entry is [string, string] => entry[1] !== undefined && entry[1] !== ''),
  );
}

/** Validates a source runs page's rows, token, total and counts before Runs reads them. */
function contentSourceRunPage(value: unknown): Result<ContentSourceRunPage, ApiFailure> {
  const page = value as Partial<ContentSourceRunPage> | null;
  const countOf = (count: unknown): count is number =>
    typeof count === 'number' && Number.isSafeInteger(count) && count >= 0;
  const counts = page?.counts;
  const valid =
    page &&
    typeof page === 'object' &&
    keyed<RunModel>('id')(page.items).ok &&
    countOf(page.pageSize) &&
    (page.nextPageToken == null || typeof page.nextPageToken === 'string') &&
    countOf(page.totalCount) &&
    counts !== null &&
    typeof counts === 'object' &&
    countOf(counts.all) &&
    countOf(counts.needsAttention) &&
    Array.isArray(counts.pipelines) &&
    counts.pipelines.every(
      (row) => row && typeof row.pipelineId === 'string' && countOf(row.all) && countOf(row.needsAttention),
    );
  return valid
    ? ResultExtensions.ok(page as ContentSourceRunPage)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates a source summary's sections, stages, attention rows and days before the Overview reads them. */
function contentSourceSummary(value: unknown): Result<ContentSourceSummaryModel, ApiFailure> {
  const summary = value as Partial<ContentSourceSummaryModel> | null;
  const isObject = (item: unknown): item is Record<string, unknown> =>
    item !== null && typeof item === 'object' && !Array.isArray(item);
  const stageKinds: readonly unknown[] = Object.values(PipelineStageKind);
  const valid =
    isObject(summary) &&
    typeof summary.contentSourceId === 'string' &&
    Array.isArray(summary.sections) &&
    summary.sections.every(
      (section) =>
        isObject(section) &&
        typeof section.pipelineId === 'string' &&
        typeof section.name === 'string' &&
        typeof section.subscribers === 'number' &&
        Array.isArray(section.stages) &&
        section.stages.every(
          (stage) =>
            isObject(stage) &&
            stageKinds.includes(stage.type) &&
            (stage.modeType === ContentSourceStageModeType.Scheduled ||
              stage.modeType === ContentSourceStageModeType.OnDemand) &&
            typeof stage.isOverdue === 'boolean' &&
            (stage.lastRun === undefined || isObject(stage.lastRun)) &&
            (stage.activeRun === undefined || isObject(stage.activeRun)),
        ),
    ) &&
    Array.isArray(summary.attention) &&
    summary.attention.every(
      (row) =>
        isObject(row) &&
        typeof row.type === 'string' &&
        (row.severityLevel === ContentSourceAttentionSeverityLevel.Warning ||
          row.severityLevel === ContentSourceAttentionSeverityLevel.Danger),
    ) &&
    Array.isArray(summary.days) &&
    summary.days.every((day) => isObject(day) && typeof day.day === 'string');
  return valid
    ? ResultExtensions.ok(summary as ContentSourceSummaryModel)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Builds an authenticated, form-agnostic console client. Credentials stay only in the caller's memory. */
export function createScfdClient(options: ScfdClientOptions = {}): ScfdClient {
  const api = createApiClientOf(options);
  const runFeed = options.runFeed ?? (options.fetch ? undefined : createRunFeedClient(options));
  const signalOf = (signal?: AbortSignal) => (signal === undefined ? {} : { signal });
  return {
    ...createRegistryClient(options),
    ...(runFeed ? { runFeed } : {}),
    subjects: createSubjectsClient(options),
    getContentSourceAsset: (contentSourceId, assetId, signal, preset) =>
      api.get(ScfdRoute.contentSourcesAssetsItem(contentSourceId, assetId), {
        ...signalOf(signal),
        ...(preset ? { query: { preset } } : {}),
        response: 'blob',
      }),
    getContentSourceImagePolicy: (signal) =>
      api.get(RegistrationRouteConstants.contentSourceImageSettings, {
        ...signalOf(signal),
        decode: object<ContentSourceImagePolicyModel>,
      }),
    saveContentSourceImagePolicy: (postPresets, signal) =>
      api.put(RegistrationRouteConstants.contentSourceImageSettings, {
        body: { postPresets },
        ...signalOf(signal),
        decode: object<ContentSourceImagePolicyModel>,
      }),
    pipelineStages: {
      list: (id, signal) =>
        api.get(ScfdRoute.pipelinesStages(id), {
          ...signalOf(signal),
          decode: list<PipelineStageModel>,
        }),
      save: (id, body, signal) =>
        api.put(ScfdRoute.pipelinesStages(id), {
          body,
          ...signalOf(signal),
          decode: (value) =>
            typeof value === 'boolean'
              ? ResultExtensions.ok(value)
              : ResultExtensions.fail(ApiFailureFactory.create('protocol')),
        }),
      discoveries: (id, cursor, limit, status, signal) =>
        api.get(ScfdRoute.pipelinesDiscoveries(id), {
          query: { limit: String(limit), ...(cursor ? { cursor } : {}), ...(status === undefined ? {} : { status }) },
          ...signalOf(signal),
          decode: cursorPage<PipelineDiscoveryModel>('id'),
        }),
      run: (id, signal) =>
        api.get(ScfdRoute.runsItem(id), {
          ...signalOf(signal),
          decode: objectWhere<RunModel>(hasRunShape),
        }),
      audit: (id, offset, limit, signal, isNewestFirst) =>
        api.get(ScfdRoute.runsAudit(id), {
          query: { offset: String(offset), limit: String(limit), ...(isNewestFirst ? { isNewestFirst: 'true' } : {}) },
          ...signalOf(signal),
          decode: list<RunAttemptModel>,
        }),
      runSteps: (id, signal) => api.get(ScfdRoute.runsSteps(id), { ...signalOf(signal), decode: list<RunStepModel> }),
    },
    getContentSourceCapabilities: (id, signal) =>
      api.get(ScfdRoute.contentSourcesCapabilities(id), {
        ...signalOf(signal),
        decode: contentSourceCapabilities,
      }),
    listTenants: (signal) =>
      api.get(RegistrationRouteConstants.tenants, { ...signalOf(signal), decode: list<TenantModel> }),
    registerTenant: (body, signal) =>
      api.post(RegistrationRouteConstants.tenants, { body, ...signalOf(signal), decode: object<TenantModel> }),
    declarePipeline: (body, signal) =>
      api.post(RegistrationRouteConstants.pipelines, {
        body,
        ...signalOf(signal),
        decode: objectWhere<PipelineModel>(hasPipelineShape),
      }),
    updatePipeline: (id, body, signal) =>
      api.put(ScfdRoute.pipelinesItem(id), {
        body,
        ...signalOf(signal),
        decode: objectWhere<PipelineModel>(hasPipelineShape),
      }),
    setPipelinePaused: (id, paused, signal) =>
      api.post(ScfdRoute.pipelinesPause(id), {
        body: { isPaused: paused },
        ...signalOf(signal),
        decode: objectWhere<PipelineModel>(hasPipelineShape),
      }),
    startRun: (pipelineId, kind = WorkType.Capture, signal) =>
      api.post(RegistrationRouteConstants.runs, {
        body: { pipelineId, type: kind },
        ...signalOf(signal),
        decode: objectWhere<RunModel>(hasRunShape),
      }),
    cancelRun: (id, signal) =>
      api.post(ScfdRoute.runsCancel(id), {
        ...signalOf(signal),
        decode: objectWhere<RunModel>(hasRunShape),
      }),
    listRuns: (pipelineIds, signal) =>
      api.get(RegistrationRouteConstants.runs, {
        query: { pipelineId: pipelineIds },
        ...signalOf(signal),
        decode: listWhere<RunModel>(hasRunShape),
      }),
    listContentSourceRuns: (contentSourceId, query, signal) =>
      api.get(ScfdRoute.contentSourcesRuns(contentSourceId), {
        query: contentSourceRunQuery(query),
        ...signalOf(signal),
        decode: contentSourceRunPage,
      }),
    getContentSourceSummary: (contentSourceId, signal) =>
      api.get(ScfdRoute.contentSourcesSummary(contentSourceId), {
        ...signalOf(signal),
        decode: contentSourceSummary,
      }),
    listHosts: (signal) =>
      api.get(RegistrationRouteConstants.hosts, {
        ...signalOf(signal),
        decode: list<HostHealthModel>,
      }),
    listPosts: (signal) =>
      api.get(RegistrationRouteConstants.posts, {
        ...signalOf(signal),
        decode: listWhere<PostModel>(hasPostShape),
      }),
    listSubscriptions: (signal) =>
      api.get(RegistrationRouteConstants.subscriptions, { ...signalOf(signal), decode: list<SubscriptionModel> }),
    subscribe: (body, signal) =>
      api.post(RegistrationRouteConstants.subscriptions, {
        body,
        ...signalOf(signal),
        decode: object<SubscriptionModel>,
      }),
    pull: (id, cursor, signal) =>
      api.get(ScfdRoute.subscriptionsEvents(id), {
        query: cursor ? { cursor } : {},
        ...signalOf(signal),
        decode: cursorPage<DeliveryEvent>('eventId'),
      }),
    listContentSourceOverview: (signal) =>
      api.get(RegistrationRouteConstants.contentSourceOverview, {
        ...signalOf(signal),
        decode: contentSourceOverviews,
      }),
    listContentPublishers: (signal) =>
      api.get(RegistrationRouteConstants.contentPublishers, {
        ...signalOf(signal),
        decode: list<ContentPublisherDto>,
      }),
    listContentSourceCatalog: (signal) =>
      api.get(RegistrationRouteConstants.contentSourceCatalog, { ...signalOf(signal), decode: catalogEntries }),
    setCatalogContentSourceTurnedOn: (key, isTurnedOn, signal) =>
      api.put(ScfdRoute.contentSourcesCatalogItem(key), {
        body: { isTurnedOn },
        ...signalOf(signal),
        decode: catalogEntry,
      }),
    setContentSourceReading: (contentSourceId, body, signal) =>
      api.put(ScfdRoute.contentSourcesReading(contentSourceId), {
        body,
        ...signalOf(signal),
        decode: object<ContentSourceHealthModel>,
      }),
    listContentSourcePosts: (contentSourceId, limit = DefaultContentSourcePostsLimit, signal) =>
      api.get(ScfdRoute.contentSourcesPosts(contentSourceId), {
        query: { limit: String(limit) },
        ...signalOf(signal),
        decode: keyed<ContentSourcePostModel>('postId'),
      }),
    queryContentSourcePosts: (contentSourceId, body, signal) =>
      api.post(ScfdRoute.contentSourcesPostsQuery(contentSourceId), {
        body,
        ...signalOf(signal),
        decode: postPage,
      }),
    getPost: (postId, signal) =>
      api.get(ScfdRoute.postsItem(postId), {
        ...signalOf(signal),
        decode: objectWhere<PostModel>(hasPostShape),
      }),
    listPostRevisions: (postId, signal) =>
      api.get(ScfdRoute.postsRevisions(postId), {
        ...signalOf(signal),
        decode: list<PostRevisionModel>,
      }),
    queryContentSourceProcessed: (contentSourceId, body, signal) =>
      api.post(ScfdRoute.contentSourcesProcessedQuery(contentSourceId), {
        body,
        ...signalOf(signal),
        decode: processedPage,
      }),
    getContentSourceProcessedPost: (contentSourceId, postId, signal) =>
      api.get(ScfdRoute.contentSourcesProcessedItem(contentSourceId, postId), {
        ...signalOf(signal),
        decode: processedDetails,
      }),
    listPostProcessing: (postId, signal, contentSourceId) =>
      api.get(ScfdRoute.postsProcessing(postId), {
        query: { ...(contentSourceId ? { contentSourceId } : {}), limit: '50' },
        ...signalOf(signal),
        decode: list<PostProcessingModel>,
      }),
  };
}
