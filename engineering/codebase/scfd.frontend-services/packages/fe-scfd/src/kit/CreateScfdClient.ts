import { ApiFailureFactory, createApiClient, type ApiFailure } from '@wow-two-beta/fe/foundation/http';
import { ResultExtensions, type Result } from '@wow-two-beta/fe/foundation/results';
import type {
  CatalogSourceModel,
  ContainerModel,
  SourceModel,
  PipelineModel,
  PipelineUpdate,
  TenantModel,
  RunModel,
  HostHealthModel,
  PostModel,
  SubscriptionModel,
  CursorPage,
  DeliveryEvent,
  WorkKind,
  SourceCapabilitiesModel,
  SourceOverviewModel,
  SourceGroupModel,
  SourceGroupDraft,
  SourceUpdate,
  SourceReadingUpdate,
  SourceHealthModel,
  SourcePostModel,
  SourcePostPage,
  SourcePostQuery,
  PostRevisionModel,
  PostProcessingModel,
  SourceFilteredPage,
  SourceProcessedPage,
  SourceProcessedPostModel,
  SourceProcessedPostDetailsModel,
  SourceProcessedQuery,
  SourceRunPage,
  SourceRunQuery,
  SourceSummaryModel,
} from '../contracts';
import { createEntitiesClient, type EntitiesClient } from './CreateEntitiesClient';
import {
  createRegistryClient,
  hasPipelineShape,
  type RegistryClient,
  type RegistryClientOptions,
} from './CreateRegistryClient';
import type { ScheduleModel } from '../contracts/PipelineModel';
import type { SourceImagePolicy, SourceImagePreset } from '../contracts/SourceImagePolicy';
import type {
  DiscoveryState,
  PipelineDiscoveryModel,
  PipelineStageModel,
  RunAttemptModel,
} from '../contracts/PipelineStagesModel';

/** Reads and configures the standalone Post Preview Capture, Post FollowUp Capture and Post Content Processing stages. */
export interface PipelineStagesClient {
  list(pipelineId: string, signal?: AbortSignal): Promise<Result<readonly PipelineStageModel[], ApiFailure>>;
  save(
    pipelineId: string,
    body: Omit<ScheduleModel, 'id' | 'nextDueAtUtc'>,
    signal?: AbortSignal,
  ): Promise<Result<boolean, ApiFailure>>;
  discoveries(
    pipelineId: string,
    offset: number,
    limit: number,
    state?: DiscoveryState,
    signal?: AbortSignal,
  ): Promise<Result<readonly PipelineDiscoveryModel[], ApiFailure>>;
  run(runId: string, signal?: AbortSignal): Promise<Result<RunModel, ApiFailure>>;
  audit(
    runId: string,
    offset: number,
    limit: number,
    signal?: AbortSignal,
    newestFirst?: boolean,
  ): Promise<Result<readonly RunAttemptModel[], ApiFailure>>;
}

/** Exposes console operations under the same contract for an embedded or remote SCFD. */
export interface ScfdClient extends RegistryClient {
  readonly pipelineStages?: PipelineStagesClient;
  /** Reads the entities posts are about; absent on a client that predates the entity reads. */
  readonly entities?: EntitiesClient;
  /** Reads private source bytes with the same credentials and session lifetime as other API calls. */
  getSourceAsset?(
    sourceId: string,
    assetId: string,
    signal?: AbortSignal,
    preset?: SourceImagePreset,
  ): Promise<Result<Blob, ApiFailure>>;
  getSourceImagePolicy?(signal?: AbortSignal): Promise<Result<SourceImagePolicy, ApiFailure>>;
  saveSourceImagePolicy?(
    postPresets: readonly SourceImagePreset[],
    signal?: AbortSignal,
  ): Promise<Result<SourceImagePolicy, ApiFailure>>;
  getSourceCapabilities(id: string, signal?: AbortSignal): Promise<Result<SourceCapabilitiesModel, ApiFailure>>;
  listTenants(signal?: AbortSignal): Promise<Result<readonly TenantModel[], ApiFailure>>;
  registerTenant(body: { slug: string; name: string }, signal?: AbortSignal): Promise<Result<TenantModel, ApiFailure>>;
  createContainer(
    body: { kind: 'pool' | 'private'; tenantId?: string; externalRef?: string },
    signal?: AbortSignal,
  ): Promise<Result<ContainerModel, ApiFailure>>;
  registerSource(
    body: Readonly<Record<string, unknown>>,
    signal?: AbortSignal,
  ): Promise<Result<SourceModel, ApiFailure>>;
  declarePipeline(
    body: Readonly<Record<string, unknown>>,
    signal?: AbortSignal,
  ): Promise<Result<PipelineModel, ApiFailure>>;
  setPipelinePaused(id: string, paused: boolean, signal?: AbortSignal): Promise<Result<PipelineModel, ApiFailure>>;
  updatePipeline(id: string, body: PipelineUpdate, signal?: AbortSignal): Promise<Result<PipelineModel, ApiFailure>>;
  startRun(pipelineId: string, kind?: WorkKind, signal?: AbortSignal): Promise<Result<RunModel, ApiFailure>>;
  cancelRun(id: string, signal?: AbortSignal): Promise<Result<RunModel, ApiFailure>>;
  listRuns(pipelineId: string, signal?: AbortSignal): Promise<Result<readonly RunModel[], ApiFailure>>;
  /**
   * Reads one keyset page of a source's runs across its pipelines, newest queued first, filtered on the server, with
   * the source's whole-history counts per pipeline. Absent on a client that predates the read.
   */
  listSourceRuns?(
    sourceId: string,
    query: SourceRunQuery,
    signal?: AbortSignal,
  ): Promise<Result<SourceRunPage, ApiFailure>>;
  /**
   * Reads what a source's Overview shows: each section's stages now and next, what needs the operator, and its days of
   * activity. Absent on a client that predates the read.
   */
  getSourceSummary?(sourceId: string, signal?: AbortSignal): Promise<Result<SourceSummaryModel, ApiFailure>>;
  listHosts(containerId: string, signal?: AbortSignal): Promise<Result<readonly HostHealthModel[], ApiFailure>>;
  listPosts(containerId: string, signal?: AbortSignal): Promise<Result<readonly PostModel[], ApiFailure>>;
  listSubscriptions(signal?: AbortSignal): Promise<Result<readonly SubscriptionModel[], ApiFailure>>;
  subscribe(
    body: {
      tenantId: string;
      containerId: string;
      pipelineId: string;
      schema?: string;
      filterKey?: string;
      context?: Readonly<Record<string, string>>;
    },
    signal?: AbortSignal,
  ): Promise<Result<SubscriptionModel, ApiFailure>>;
  pull(id: string, cursor?: string, signal?: AbortSignal): Promise<Result<CursorPage<DeliveryEvent>, ApiFailure>>;
  /** Reads every source of a container with its sections, last collection, 14-day trend and health. */
  listSourceOverview(
    containerId: string,
    signal?: AbortSignal,
  ): Promise<Result<readonly SourceOverviewModel[], ApiFailure>>;
  /** Reads the groups a container's sources are filed under. */
  listSourceGroups(containerId: string, signal?: AbortSignal): Promise<Result<readonly SourceGroupModel[], ApiFailure>>;
  /** Declares a group, idempotent by name. */
  createSourceGroup(body: SourceGroupDraft, signal?: AbortSignal): Promise<Result<SourceGroupModel, ApiFailure>>;
  /** Reads every source the image registers with whether this instance turned it on; operators only. */
  listSourceCatalog(signal?: AbortSignal): Promise<Result<readonly CatalogSourceModel[], ApiFailure>>;
  /** Turns one catalog entry on or off; a `new` entry is set up first. Answers with the updated entry. */
  setCatalogSourceTurnedOn(
    key: string,
    turnedOn: boolean,
    signal?: AbortSignal,
  ): Promise<Result<CatalogSourceModel, ApiFailure>>;
  /** Sets a source's display name and group. */
  updateSource(sourceId: string, body: SourceUpdate, signal?: AbortSignal): Promise<Result<SourceModel, ApiFailure>>;
  /** Sets the gap between two page reads of a source's host; answers with the source's health. */
  setSourceReading(
    sourceId: string,
    body: SourceReadingUpdate,
    signal?: AbortSignal,
  ): Promise<Result<SourceHealthModel, ApiFailure>>;
  /** Reads a source's posts, newest first. */
  listSourcePosts(
    sourceId: string,
    limit?: number,
    signal?: AbortSignal,
  ): Promise<Result<readonly SourcePostModel[], ApiFailure>>;
  /** Searches, filters and sorts saved posts before paging, with facets and counts over the whole source. */
  querySourcePosts(
    sourceId: string,
    query: SourcePostQuery,
    signal?: AbortSignal,
  ): Promise<Result<SourcePostPage, ApiFailure>>;
  /** Reads one post with its links, inside the container that holds it. */
  getPost(postId: string, containerId: string, signal?: AbortSignal): Promise<Result<PostModel, ApiFailure>>;
  /**
   * Reads a post's revisions, newest first; empty for a post older than revision tracking. Naming the post's container
   * reads that one container; without it the service searches every container the caller may read.
   */
  listPostRevisions(
    postId: string,
    signal?: AbortSignal,
    containerId?: string,
  ): Promise<Result<readonly PostRevisionModel[], ApiFailure>>;
  /** Reads one page of a source's processed posts under the general query: search, filters, sort and facets. */
  querySourceProcessed?(
    sourceId: string,
    query: SourceProcessedQuery,
    signal?: AbortSignal,
  ): Promise<Result<SourceProcessedPage, ApiFailure>>;
  /** Reads one processed post in full: its tags and extraction, the quotes behind the extracted fields and each AI pass. */
  getSourceProcessedPost?(
    sourceId: string,
    postId: string,
    signal?: AbortSignal,
  ): Promise<Result<SourceProcessedPostDetailsModel, ApiFailure>>;
  /** Reads saved processing results within the post's container, optionally for one source. */
  listPostProcessing?(
    postId: string,
    containerId: string,
    signal?: AbortSignal,
    sourceId?: string,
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
function sourceOverviews(value: unknown): Result<readonly SourceOverviewModel[], ApiFailure> {
  const ok =
    Array.isArray(value) &&
    value.every((item) => {
      const row = item as Partial<SourceOverviewModel> | null;
      return (
        row !== null &&
        typeof row === 'object' &&
        typeof row.sourceId === 'string' &&
        typeof row.name === 'string' &&
        typeof row.state === 'string' &&
        Array.isArray(row.newPostsDaily) &&
        Array.isArray(row.sections) &&
        row.health !== null &&
        typeof row.health === 'object'
      );
    });
  return ok
    ? ResultExtensions.ok(value as readonly SourceOverviewModel[])
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Whether a value is a catalog entry with the fields the Available page and the Settings confirm read. */
function isCatalogEntry(value: unknown): value is CatalogSourceModel {
  const row = value as Partial<CatalogSourceModel> | null;
  return (
    row !== null &&
    typeof row === 'object' &&
    typeof row.key === 'string' &&
    typeof row.name === 'string' &&
    (row.state === 'new' || row.state === 'on' || row.state === 'off') &&
    (row.kind === 'events' || row.kind === 'listings') &&
    typeof row.channels === 'number' &&
    Array.isArray(row.hosts) &&
    Array.isArray(row.sources)
  );
}

/** Validates the catalog list before the Available page draws an entry. */
function catalogEntries(value: unknown): Result<readonly CatalogSourceModel[], ApiFailure> {
  return Array.isArray(value) && value.every(isCatalogEntry)
    ? ResultExtensions.ok(value as readonly CatalogSourceModel[])
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates the entry a switch answers with. */
function catalogEntry(value: unknown): Result<CatalogSourceModel, ApiFailure> {
  return isCatalogEntry(value)
    ? ResultExtensions.ok(value)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates discovery before presentation uses the runtime's configuration fields. */
function sourceCapabilities(value: unknown): Result<SourceCapabilitiesModel, ApiFailure> {
  if (!value || typeof value !== 'object' || Array.isArray(value))
    return ResultExtensions.fail(ApiFailureFactory.create('protocol'));
  const row = value as Partial<SourceCapabilitiesModel>;
  const configuration = row.configuration;
  const kinds = [
    'capture',
    'postPreviewCapture',
    'postFollowUpCapture',
    'postContentProcessing',
    'refresh',
    'sweep',
    'check',
    'metrics',
    'link',
    'intake',
  ];
  return typeof row.sourceId === 'string' &&
    Array.isArray(row.workKinds) &&
    row.workKinds.every((kind) => kinds.includes(kind)) &&
    configuration &&
    typeof configuration.displayName === 'string' &&
    ['ready', 'configurationRequired', 'unavailable'].includes(configuration.readiness) &&
    configuration.scopeSchema &&
    typeof configuration.scopeSchema === 'object' &&
    !Array.isArray(configuration.scopeSchema)
    ? ResultExtensions.ok(row as SourceCapabilitiesModel)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates a general query's page: its items, counts and facets, before the filter bar reads them. */
function filteredPage<Item>(isItem: (item: unknown) => boolean) {
  return (value: unknown): Result<SourceFilteredPage<Item>, ApiFailure> => {
    const page = value as Partial<SourceFilteredPage<Item>> | null;
    const countOf = (value: unknown): value is number =>
      typeof value === 'number' && Number.isSafeInteger(value) && value >= 0;
    const valid =
      page &&
      Array.isArray(page.items) &&
      page.items.every(isItem) &&
      (page.nextCursor == null || typeof page.nextCursor === 'string') &&
      countOf(page.matched) &&
      countOf(page.total) &&
      (page.ignored === undefined ||
        (Array.isArray(page.ignored) && page.ignored.every((key) => typeof key === 'string'))) &&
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
      ? ResultExtensions.ok({ ...page, ignored: page.ignored ?? [] } as SourceFilteredPage<Item>)
      : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
  };
}

/** Validates a posts query's page: each post keyed by `postId`. */
const postPage = filteredPage<SourcePostModel>(
  (item) => item !== null && typeof item === 'object' && typeof (item as SourcePostModel).postId === 'string',
);

/** Validates a processed page: each item with its title and tags, before a card reads them. */
const processedPage = filteredPage<SourceProcessedPostModel>((value) => {
  const item = value as SourceProcessedPostModel | null;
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
function processedDetails(value: unknown): Result<SourceProcessedPostDetailsModel, ApiFailure> {
  const details = value as Partial<SourceProcessedPostDetailsModel> | null;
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
    ? ResultExtensions.ok(details as SourceProcessedPostDetailsModel)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Writes a source runs query as the route's query string, leaving out what the caller did not set. */
function sourceRunQuery(query: SourceRunQuery): Record<string, string> {
  return Object.fromEntries(
    Object.entries({
      pipelineId: query.pipelineId,
      needsAttention: query.needsAttention === undefined ? undefined : String(query.needsAttention),
      from: query.from,
      to: query.to,
      pageToken: query.pageToken,
      pageSize: query.pageSize === undefined ? undefined : String(query.pageSize),
    }).filter((entry): entry is [string, string] => entry[1] !== undefined && entry[1] !== ''),
  );
}

/** Validates a source runs page's rows, token, total and counts before Runs reads them. */
function sourceRunPage(value: unknown): Result<SourceRunPage, ApiFailure> {
  const page = value as Partial<SourceRunPage> | null;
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
    ? ResultExtensions.ok(page as SourceRunPage)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates a source summary's sections, stages, attention rows and days before the Overview reads them. */
function sourceSummary(value: unknown): Result<SourceSummaryModel, ApiFailure> {
  const summary = value as Partial<SourceSummaryModel> | null;
  const isObject = (item: unknown): item is Record<string, unknown> =>
    item !== null && typeof item === 'object' && !Array.isArray(item);
  const stageKinds: readonly unknown[] = ['postPreviewCapture', 'postFollowUpCapture', 'postContentProcessing'];
  const valid =
    isObject(summary) &&
    typeof summary.sourceId === 'string' &&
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
            stageKinds.includes(stage.kind) &&
            (stage.mode === 'scheduled' || stage.mode === 'onDemand') &&
            typeof stage.overdue === 'boolean' &&
            (stage.lastRun === undefined || isObject(stage.lastRun)) &&
            (stage.activeRun === undefined || isObject(stage.activeRun)),
        ),
    ) &&
    Array.isArray(summary.attention) &&
    summary.attention.every(
      (row) =>
        isObject(row) && typeof row.kind === 'string' && (row.severity === 'warning' || row.severity === 'danger'),
    ) &&
    Array.isArray(summary.days) &&
    summary.days.every((day) => isObject(day) && typeof day.day === 'string');
  return valid
    ? ResultExtensions.ok(summary as SourceSummaryModel)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Builds an authenticated, form-agnostic console client. Credentials stay only in the caller's memory. */
export function createScfdClient(options: RegistryClientOptions = {}): ScfdClient {
  const api = createApiClient({
    baseUrl: options.baseUrl?.replace(/\/+$/, '') ?? '',
    ...(options.apiKey !== undefined ? { defaultHeaders: { 'X-Api-Key': options.apiKey } } : {}),
    ...(options.credentials !== undefined ? { credentials: options.credentials } : {}),
    ...(options.fetch !== undefined ? { fetch: options.fetch } : {}),
    ...(options.scope !== undefined ? { scope: options.scope } : {}),
    ...(options.onUnauthorized !== undefined ? { onUnauthorized: options.onUnauthorized } : {}),
    ...(options.antiforgery !== undefined ? { antiforgery: options.antiforgery } : {}),
    retry: false,
  });
  const signalOf = (signal?: AbortSignal) => (signal === undefined ? {} : { signal });
  return {
    ...createRegistryClient(options),
    entities: createEntitiesClient(options),
    getSourceAsset: (sourceId, assetId, signal, preset) =>
      api.get(`/api/sources/${encodeURIComponent(sourceId)}/assets/${encodeURIComponent(assetId)}`, {
        ...signalOf(signal),
        ...(preset ? { query: { preset } } : {}),
        response: 'blob',
      }),
    getSourceImagePolicy: (signal) =>
      api.get('/api/settings/source-images', { ...signalOf(signal), decode: object<SourceImagePolicy> }),
    saveSourceImagePolicy: (postPresets, signal) =>
      api.put('/api/settings/source-images', {
        body: { postPresets },
        ...signalOf(signal),
        decode: object<SourceImagePolicy>,
      }),
    pipelineStages: {
      list: (id, signal) =>
        api.get(`/api/pipelines/${encodeURIComponent(id)}/stages`, {
          ...signalOf(signal),
          decode: list<PipelineStageModel>,
        }),
      save: (id, body, signal) =>
        api.put(`/api/pipelines/${encodeURIComponent(id)}/stages`, {
          body,
          ...signalOf(signal),
          decode: (value) =>
            typeof value === 'boolean'
              ? ResultExtensions.ok(value)
              : ResultExtensions.fail(ApiFailureFactory.create('protocol')),
        }),
      discoveries: (id, offset, limit, state, signal) =>
        api.get(`/api/pipelines/${encodeURIComponent(id)}/discoveries`, {
          query: { offset: String(offset), limit: String(limit), ...(state === undefined ? {} : { state }) },
          ...signalOf(signal),
          decode: list<PipelineDiscoveryModel>,
        }),
      run: (id, signal) =>
        api.get(`/api/runs/${encodeURIComponent(id)}`, {
          ...signalOf(signal),
          decode: objectWhere<RunModel>(hasRunShape),
        }),
      audit: (id, offset, limit, signal, newestFirst) =>
        api.get(`/api/runs/${encodeURIComponent(id)}/audit`, {
          query: { offset: String(offset), limit: String(limit), ...(newestFirst ? { newestFirst: 'true' } : {}) },
          ...signalOf(signal),
          decode: list<RunAttemptModel>,
        }),
    },
    getSourceCapabilities: (id, signal) =>
      api.get(`/api/sources/${encodeURIComponent(id)}/capabilities`, {
        ...signalOf(signal),
        decode: sourceCapabilities,
      }),
    listTenants: (signal) => api.get('/api/tenants', { ...signalOf(signal), decode: list<TenantModel> }),
    registerTenant: (body, signal) =>
      api.post('/api/tenants', { body, ...signalOf(signal), decode: object<TenantModel> }),
    createContainer: (body, signal) =>
      api.post('/api/containers', { body, ...signalOf(signal), decode: object<ContainerModel> }),
    registerSource: (body, signal) =>
      api.post('/api/sources', { body, ...signalOf(signal), decode: object<SourceModel> }),
    declarePipeline: (body, signal) =>
      api.post('/api/pipelines', { body, ...signalOf(signal), decode: objectWhere<PipelineModel>(hasPipelineShape) }),
    updatePipeline: (id, body, signal) =>
      api.put(`/api/pipelines/${encodeURIComponent(id)}`, {
        body,
        ...signalOf(signal),
        decode: objectWhere<PipelineModel>(hasPipelineShape),
      }),
    setPipelinePaused: (id, paused, signal) =>
      api.post(`/api/pipelines/${encodeURIComponent(id)}/pause`, {
        body: { paused },
        ...signalOf(signal),
        decode: objectWhere<PipelineModel>(hasPipelineShape),
      }),
    startRun: (pipelineId, kind = 'capture', signal) =>
      api.post('/api/runs', {
        body: { pipelineId, kind },
        ...signalOf(signal),
        decode: objectWhere<RunModel>(hasRunShape),
      }),
    cancelRun: (id, signal) =>
      api.post(`/api/runs/${encodeURIComponent(id)}/cancel`, {
        ...signalOf(signal),
        decode: objectWhere<RunModel>(hasRunShape),
      }),
    listRuns: (pipelineId, signal) =>
      api.get('/api/runs', { query: { pipelineId }, ...signalOf(signal), decode: listWhere<RunModel>(hasRunShape) }),
    listSourceRuns: (sourceId, query, signal) =>
      api.get(`/api/sources/${encodeURIComponent(sourceId)}/runs`, {
        query: sourceRunQuery(query),
        ...signalOf(signal),
        decode: sourceRunPage,
      }),
    getSourceSummary: (sourceId, signal) =>
      api.get(`/api/sources/${encodeURIComponent(sourceId)}/summary`, {
        ...signalOf(signal),
        decode: sourceSummary,
      }),
    listHosts: (containerId, signal) =>
      api.get('/api/hosts', { query: { containerId }, ...signalOf(signal), decode: list<HostHealthModel> }),
    listPosts: (containerId, signal) =>
      api.get('/api/posts', {
        query: { containerId },
        ...signalOf(signal),
        decode: listWhere<PostModel>(hasPostShape),
      }),
    listSubscriptions: (signal) =>
      api.get('/api/subscriptions', { ...signalOf(signal), decode: list<SubscriptionModel> }),
    subscribe: (body, signal) =>
      api.post('/api/subscriptions', { body, ...signalOf(signal), decode: object<SubscriptionModel> }),
    pull: (id, cursor, signal) =>
      api.get(`/api/subscriptions/${encodeURIComponent(id)}/events`, {
        query: cursor ? { cursor } : {},
        ...signalOf(signal),
        decode(value) {
          if (
            value === null ||
            typeof value !== 'object' ||
            !('data' in value) ||
            !Array.isArray(value.data) ||
            !('next' in value) ||
            typeof value.next !== 'string' ||
            !('hasMore' in value) ||
            typeof value.hasMore !== 'boolean'
          )
            return ResultExtensions.fail(ApiFailureFactory.create('protocol'));
          return ResultExtensions.ok(value as unknown as CursorPage<DeliveryEvent>);
        },
      }),
    listSourceOverview: (containerId, signal) =>
      api.get('/api/sources/overview', { query: { containerId }, ...signalOf(signal), decode: sourceOverviews }),
    listSourceGroups: (containerId, signal) =>
      api.get('/api/sources/groups', { query: { containerId }, ...signalOf(signal), decode: list<SourceGroupModel> }),
    createSourceGroup: (body, signal) =>
      api.post('/api/sources/groups', { body, ...signalOf(signal), decode: object<SourceGroupModel> }),
    listSourceCatalog: (signal) => api.get('/api/sources/catalog', { ...signalOf(signal), decode: catalogEntries }),
    setCatalogSourceTurnedOn: (key, turnedOn, signal) =>
      api.put(`/api/sources/catalog/${encodeURIComponent(key)}`, {
        body: { turnedOn },
        ...signalOf(signal),
        decode: catalogEntry,
      }),
    updateSource: (sourceId, body, signal) =>
      api.put(`/api/sources/${encodeURIComponent(sourceId)}`, {
        body,
        ...signalOf(signal),
        decode: object<SourceModel>,
      }),
    setSourceReading: (sourceId, body, signal) =>
      api.put(`/api/sources/${encodeURIComponent(sourceId)}/reading`, {
        body,
        ...signalOf(signal),
        decode: object<SourceHealthModel>,
      }),
    listSourcePosts: (sourceId, limit = 200, signal) =>
      api.get(`/api/sources/${encodeURIComponent(sourceId)}/posts`, {
        query: { limit: String(limit) },
        ...signalOf(signal),
        decode: keyed<SourcePostModel>('postId'),
      }),
    querySourcePosts: (sourceId, body, signal) =>
      api.post(`/api/sources/${encodeURIComponent(sourceId)}/posts/query`, {
        body,
        ...signalOf(signal),
        decode: postPage,
      }),
    getPost: (postId, containerId, signal) =>
      api.get(`/api/posts/${encodeURIComponent(postId)}`, {
        query: { containerId },
        ...signalOf(signal),
        decode: objectWhere<PostModel>(hasPostShape),
      }),
    listPostRevisions: (postId, signal, containerId) =>
      api.get(`/api/posts/${encodeURIComponent(postId)}/revisions`, {
        ...(containerId ? { query: { containerId } } : {}),
        ...signalOf(signal),
        decode: list<PostRevisionModel>,
      }),
    querySourceProcessed: (sourceId, body, signal) =>
      api.post(`/api/sources/${encodeURIComponent(sourceId)}/processed/query`, {
        body,
        ...signalOf(signal),
        decode: processedPage,
      }),
    getSourceProcessedPost: (sourceId, postId, signal) =>
      api.get(`/api/sources/${encodeURIComponent(sourceId)}/processed/${encodeURIComponent(postId)}`, {
        ...signalOf(signal),
        decode: processedDetails,
      }),
    listPostProcessing: (postId, containerId, signal, sourceId) =>
      api.get(`/api/posts/${encodeURIComponent(postId)}/processing`, {
        query: { containerId, ...(sourceId ? { sourceId } : {}), limit: '50' },
        ...signalOf(signal),
        decode: list<PostProcessingModel>,
      }),
  };
}
