import { ApiFailureFactory, createApiClient, type ApiFailure } from '@wow-two-beta/fe/foundation/http';
import { ResultExtensions, type Result } from '@wow-two-beta/fe/foundation/results';
import {
  type CatalogPostSourceModel,
  type PostSourceModel,
  type PipelineModel,
  type PipelineUpdate,
  type TenantModel,
  type RunModel,
  type HostHealthModel,
  type PostModel,
  type SubscriptionModel,
  type CursorPage,
  type DeliveryEvent,
  type PostSourceCapabilitiesModel,
  type PostSourceOverviewModel,
  type PostPublisherModel,
  type PostPublisherDraft,
  type PostSourceUpdate,
  type PostSourceReadingUpdate,
  type PostSourceHealthModel,
  type PostSourcePostModel,
  type PostSourcePostPage,
  type PostSourcePostQuery,
  type PostRevisionModel,
  type PostProcessingModel,
  type PostSourceFilteredPage,
  type PostSourceProcessedPage,
  type PostSourceProcessedPostModel,
  type PostSourceProcessedPostDetailsModel,
  type PostSourceProcessedQuery,
  type PostSourceRunPage,
  type PostSourceRunQuery,
  type PostSourceSummaryModel,
  RegistrationRouteConstants,
  CatalogPostSourceState,
  CatalogPostSourceKind,
  WorkKind,
  StageMode,
  AttentionSeverity,
  PostSourceReadiness,
} from '../contracts';
import { createSubjectsClient, type SubjectsClient } from './CreateSubjectsClient';
import {
  createRegistryClient,
  hasPipelineShape,
  type RegistryClient,
  type RegistryClientOptions,
} from './CreateRegistryClient';
import type { ScheduleModel } from '../contracts/PipelineModel';
import type { PostSourceImagePolicy, PostSourceImagePreset } from '../contracts/PostSourceImagePolicy';
import {
  type DiscoveryState,
  type PipelineDiscoveryModel,
  type PipelineStageModel,
  type RunAttemptModel,
  PipelineStageKind,
} from '../contracts/PipelineStagesModel';

/** The service's route paths with their ids filled in and encoded; the fixed ones come from `RegistrationRouteConstants`. @internal */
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
  postSourcesAssetsItem: (postSourceId: string, assetId: string) =>
    `${RegistrationRouteConstants.postSources}/${encodeURIComponent(postSourceId)}/assets/${encodeURIComponent(assetId)}`,
  postSourcesCapabilities: (id: string) =>
    `${RegistrationRouteConstants.postSources}/${encodeURIComponent(id)}/capabilities`,
  postSourcesCatalogItem: (key: string) =>
    `${RegistrationRouteConstants.postSources}/catalog/${encodeURIComponent(key)}`,
  postSourcesItem: (postSourceId: string) =>
    `${RegistrationRouteConstants.postSources}/${encodeURIComponent(postSourceId)}`,
  postSourcesPosts: (postSourceId: string) =>
    `${RegistrationRouteConstants.postSources}/${encodeURIComponent(postSourceId)}/posts`,
  postSourcesPostsQuery: (postSourceId: string) =>
    `${RegistrationRouteConstants.postSources}/${encodeURIComponent(postSourceId)}/posts/query`,
  postSourcesProcessedItem: (postSourceId: string, postId: string) =>
    `${RegistrationRouteConstants.postSources}/${encodeURIComponent(postSourceId)}/processed/${encodeURIComponent(postId)}`,
  postSourcesProcessedQuery: (postSourceId: string) =>
    `${RegistrationRouteConstants.postSources}/${encodeURIComponent(postSourceId)}/processed/query`,
  postSourcesReading: (postSourceId: string) =>
    `${RegistrationRouteConstants.postSources}/${encodeURIComponent(postSourceId)}/reading`,
  postSourcesRuns: (postSourceId: string) =>
    `${RegistrationRouteConstants.postSources}/${encodeURIComponent(postSourceId)}/runs`,
  postSourcesSummary: (postSourceId: string) =>
    `${RegistrationRouteConstants.postSources}/${encodeURIComponent(postSourceId)}/summary`,
  subscriptionsEvents: (id: string) => `${RegistrationRouteConstants.subscriptions}/${encodeURIComponent(id)}/events`,
} as const;

/** The slashes at the end of a base url. @internal */
const TrailingSlashes = /\/+$/;

/** The most posts a source read asks for when the caller names no limit (posts). @internal */
const DefaultPostSourcePostsLimit = 200;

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
  /** Reads the subjects posts are about; absent on a client that predates the subject reads. */
  readonly subjects?: SubjectsClient;
  /** Reads private source bytes with the same credentials and session lifetime as other API calls. */
  getPostSourceAsset?(
    postSourceId: string,
    assetId: string,
    signal?: AbortSignal,
    preset?: PostSourceImagePreset,
  ): Promise<Result<Blob, ApiFailure>>;
  getPostSourceImagePolicy?(signal?: AbortSignal): Promise<Result<PostSourceImagePolicy, ApiFailure>>;
  savePostSourceImagePolicy?(
    postPresets: readonly PostSourceImagePreset[],
    signal?: AbortSignal,
  ): Promise<Result<PostSourceImagePolicy, ApiFailure>>;
  getPostSourceCapabilities(id: string, signal?: AbortSignal): Promise<Result<PostSourceCapabilitiesModel, ApiFailure>>;
  listTenants(signal?: AbortSignal): Promise<Result<readonly TenantModel[], ApiFailure>>;
  registerTenant(body: { slug: string; name: string }, signal?: AbortSignal): Promise<Result<TenantModel, ApiFailure>>;
  registerPostSource(
    body: Readonly<Record<string, unknown>>,
    signal?: AbortSignal,
  ): Promise<Result<PostSourceModel, ApiFailure>>;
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
  listPostSourceRuns?(
    postSourceId: string,
    query: PostSourceRunQuery,
    signal?: AbortSignal,
  ): Promise<Result<PostSourceRunPage, ApiFailure>>;
  /**
   * Reads what a source's Overview shows: each section's stages now and next, what needs the operator, and its days of
   * activity. Absent on a client that predates the read.
   */
  getPostSourceSummary?(
    postSourceId: string,
    signal?: AbortSignal,
  ): Promise<Result<PostSourceSummaryModel, ApiFailure>>;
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
  listPostSourceOverview(signal?: AbortSignal): Promise<Result<readonly PostSourceOverviewModel[], ApiFailure>>;
  /** Reads the publishers the pool's sources are filed under. */
  listPostPublishers(signal?: AbortSignal): Promise<Result<readonly PostPublisherModel[], ApiFailure>>;
  /** Declares a publisher, idempotent by name. */
  createPostPublisher(body: PostPublisherDraft, signal?: AbortSignal): Promise<Result<PostPublisherModel, ApiFailure>>;
  /** Reads every source the image registers with whether this instance turned it on; operators only. */
  listPostSourceCatalog(signal?: AbortSignal): Promise<Result<readonly CatalogPostSourceModel[], ApiFailure>>;
  /** Turns one catalog entry on or off; a `new` entry is set up first. Answers with the updated entry. */
  setCatalogPostSourceTurnedOn(
    key: string,
    turnedOn: boolean,
    signal?: AbortSignal,
  ): Promise<Result<CatalogPostSourceModel, ApiFailure>>;
  /** Sets a source's display name and publisher. */
  updatePostSource(
    postSourceId: string,
    body: PostSourceUpdate,
    signal?: AbortSignal,
  ): Promise<Result<PostSourceModel, ApiFailure>>;
  /** Sets the gap between two page reads of a source's host; answers with the source's health. */
  setPostSourceReading(
    postSourceId: string,
    body: PostSourceReadingUpdate,
    signal?: AbortSignal,
  ): Promise<Result<PostSourceHealthModel, ApiFailure>>;
  /** Reads a source's posts, newest first. */
  listPostSourcePosts(
    postSourceId: string,
    limit?: number,
    signal?: AbortSignal,
  ): Promise<Result<readonly PostSourcePostModel[], ApiFailure>>;
  /** Searches, filters and sorts saved posts before paging, with facets and counts over the whole source. */
  queryPostSourcePosts(
    postSourceId: string,
    query: PostSourcePostQuery,
    signal?: AbortSignal,
  ): Promise<Result<PostSourcePostPage, ApiFailure>>;
  /** Reads one post with its links. */
  getPost(postId: string, signal?: AbortSignal): Promise<Result<PostModel, ApiFailure>>;
  /**
   * Reads a post's revisions, newest first; empty for a post older than revision tracking. */
  listPostRevisions(postId: string, signal?: AbortSignal): Promise<Result<readonly PostRevisionModel[], ApiFailure>>;
  /** Reads one page of a source's processed posts under the general query: search, filters, sort and facets. */
  queryPostSourceProcessed?(
    postSourceId: string,
    query: PostSourceProcessedQuery,
    signal?: AbortSignal,
  ): Promise<Result<PostSourceProcessedPage, ApiFailure>>;
  /** Reads one processed post in full: its tags and extraction, the quotes behind the extracted fields and each AI pass. */
  getPostSourceProcessedPost?(
    postSourceId: string,
    postId: string,
    signal?: AbortSignal,
  ): Promise<Result<PostSourceProcessedPostDetailsModel, ApiFailure>>;
  /** Reads saved processing results of a post, optionally for one source. */
  listPostProcessing?(
    postId: string,
    signal?: AbortSignal,
    postSourceId?: string,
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
function postSourceOverviews(value: unknown): Result<readonly PostSourceOverviewModel[], ApiFailure> {
  const ok =
    Array.isArray(value) &&
    value.every((item) => {
      const row = item as Partial<PostSourceOverviewModel> | null;
      return (
        row !== null &&
        typeof row === 'object' &&
        typeof row.postSourceId === 'string' &&
        typeof row.name === 'string' &&
        typeof row.state === 'string' &&
        Array.isArray(row.newPostsDaily) &&
        Array.isArray(row.sections) &&
        row.health !== null &&
        typeof row.health === 'object'
      );
    });
  return ok
    ? ResultExtensions.ok(value as readonly PostSourceOverviewModel[])
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Whether a value is a catalog entry with the fields the Available page and the Settings confirm read. */
function isCatalogEntry(value: unknown): value is CatalogPostSourceModel {
  const row = value as Partial<CatalogPostSourceModel> | null;
  return (
    row !== null &&
    typeof row === 'object' &&
    typeof row.key === 'string' &&
    typeof row.name === 'string' &&
    (Object.values(CatalogPostSourceState) as readonly unknown[]).includes(row.state) &&
    (Object.values(CatalogPostSourceKind) as readonly unknown[]).includes(row.kind) &&
    typeof row.channels === 'number' &&
    Array.isArray(row.hosts) &&
    Array.isArray(row.postSources)
  );
}

/** Validates the catalog list before the Available page draws an entry. */
function catalogEntries(value: unknown): Result<readonly CatalogPostSourceModel[], ApiFailure> {
  return Array.isArray(value) && value.every(isCatalogEntry)
    ? ResultExtensions.ok(value as readonly CatalogPostSourceModel[])
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates the entry a switch answers with. */
function catalogEntry(value: unknown): Result<CatalogPostSourceModel, ApiFailure> {
  return isCatalogEntry(value)
    ? ResultExtensions.ok(value)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates discovery before presentation uses the runtime's configuration fields. */
function postSourceCapabilities(value: unknown): Result<PostSourceCapabilitiesModel, ApiFailure> {
  if (!value || typeof value !== 'object' || Array.isArray(value))
    return ResultExtensions.fail(ApiFailureFactory.create('protocol'));
  const row = value as Partial<PostSourceCapabilitiesModel>;
  const configuration = row.configuration;
  const kinds: readonly unknown[] = Object.values(WorkKind);
  return typeof row.postSourceId === 'string' &&
    Array.isArray(row.workKinds) &&
    row.workKinds.every((kind) => kinds.includes(kind)) &&
    configuration &&
    typeof configuration.displayName === 'string' &&
    (Object.values(PostSourceReadiness) as unknown[]).includes(configuration.readiness) &&
    configuration.scopeSchema &&
    typeof configuration.scopeSchema === 'object' &&
    !Array.isArray(configuration.scopeSchema)
    ? ResultExtensions.ok(row as PostSourceCapabilitiesModel)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates a general query's page: its items, counts and facets, before the filter bar reads them. */
function filteredPage<Item>(isItem: (item: unknown) => boolean) {
  return (value: unknown): Result<PostSourceFilteredPage<Item>, ApiFailure> => {
    const page = value as Partial<PostSourceFilteredPage<Item>> | null;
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
      ? ResultExtensions.ok({ ...page, ignored: page.ignored ?? [] } as PostSourceFilteredPage<Item>)
      : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
  };
}

/** Validates a posts query's page: each post keyed by `postId`. */
const postPage = filteredPage<PostSourcePostModel>(
  (item) => item !== null && typeof item === 'object' && typeof (item as PostSourcePostModel).postId === 'string',
);

/** Validates a processed page: each item with its title and tags, before a card reads them. */
const processedPage = filteredPage<PostSourceProcessedPostModel>((value) => {
  const item = value as PostSourceProcessedPostModel | null;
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
function processedDetails(value: unknown): Result<PostSourceProcessedPostDetailsModel, ApiFailure> {
  const details = value as Partial<PostSourceProcessedPostDetailsModel> | null;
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
    ? ResultExtensions.ok(details as PostSourceProcessedPostDetailsModel)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Writes a source runs query as the route's query string, leaving out what the caller did not set. */
function postSourceRunQuery(query: PostSourceRunQuery): Record<string, string> {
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
function postSourceRunPage(value: unknown): Result<PostSourceRunPage, ApiFailure> {
  const page = value as Partial<PostSourceRunPage> | null;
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
    ? ResultExtensions.ok(page as PostSourceRunPage)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Validates a source summary's sections, stages, attention rows and days before the Overview reads them. */
function postSourceSummary(value: unknown): Result<PostSourceSummaryModel, ApiFailure> {
  const summary = value as Partial<PostSourceSummaryModel> | null;
  const isObject = (item: unknown): item is Record<string, unknown> =>
    item !== null && typeof item === 'object' && !Array.isArray(item);
  const stageKinds: readonly unknown[] = Object.values(PipelineStageKind);
  const valid =
    isObject(summary) &&
    typeof summary.postSourceId === 'string' &&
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
            (stage.mode === StageMode.Scheduled || stage.mode === StageMode.OnDemand) &&
            typeof stage.overdue === 'boolean' &&
            (stage.lastRun === undefined || isObject(stage.lastRun)) &&
            (stage.activeRun === undefined || isObject(stage.activeRun)),
        ),
    ) &&
    Array.isArray(summary.attention) &&
    summary.attention.every(
      (row) =>
        isObject(row) &&
        typeof row.kind === 'string' &&
        (row.severity === AttentionSeverity.Warning || row.severity === AttentionSeverity.Danger),
    ) &&
    Array.isArray(summary.days) &&
    summary.days.every((day) => isObject(day) && typeof day.day === 'string');
  return valid
    ? ResultExtensions.ok(summary as PostSourceSummaryModel)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Builds an authenticated, form-agnostic console client. Credentials stay only in the caller's memory. */
export function createScfdClient(options: RegistryClientOptions = {}): ScfdClient {
  const api = createApiClient({
    baseUrl: options.baseUrl?.replace(TrailingSlashes, '') ?? '',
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
    subjects: createSubjectsClient(options),
    getPostSourceAsset: (postSourceId, assetId, signal, preset) =>
      api.get(ScfdRoute.postSourcesAssetsItem(postSourceId, assetId), {
        ...signalOf(signal),
        ...(preset ? { query: { preset } } : {}),
        response: 'blob',
      }),
    getPostSourceImagePolicy: (signal) =>
      api.get(RegistrationRouteConstants.postSourceImageSettings, {
        ...signalOf(signal),
        decode: object<PostSourceImagePolicy>,
      }),
    savePostSourceImagePolicy: (postPresets, signal) =>
      api.put(RegistrationRouteConstants.postSourceImageSettings, {
        body: { postPresets },
        ...signalOf(signal),
        decode: object<PostSourceImagePolicy>,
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
      discoveries: (id, offset, limit, state, signal) =>
        api.get(ScfdRoute.pipelinesDiscoveries(id), {
          query: { offset: String(offset), limit: String(limit), ...(state === undefined ? {} : { state }) },
          ...signalOf(signal),
          decode: list<PipelineDiscoveryModel>,
        }),
      run: (id, signal) =>
        api.get(ScfdRoute.runsItem(id), {
          ...signalOf(signal),
          decode: objectWhere<RunModel>(hasRunShape),
        }),
      audit: (id, offset, limit, signal, newestFirst) =>
        api.get(ScfdRoute.runsAudit(id), {
          query: { offset: String(offset), limit: String(limit), ...(newestFirst ? { newestFirst: 'true' } : {}) },
          ...signalOf(signal),
          decode: list<RunAttemptModel>,
        }),
    },
    getPostSourceCapabilities: (id, signal) =>
      api.get(ScfdRoute.postSourcesCapabilities(id), {
        ...signalOf(signal),
        decode: postSourceCapabilities,
      }),
    listTenants: (signal) =>
      api.get(RegistrationRouteConstants.tenants, { ...signalOf(signal), decode: list<TenantModel> }),
    registerTenant: (body, signal) =>
      api.post(RegistrationRouteConstants.tenants, { body, ...signalOf(signal), decode: object<TenantModel> }),
    registerPostSource: (body, signal) =>
      api.post(RegistrationRouteConstants.postSources, { body, ...signalOf(signal), decode: object<PostSourceModel> }),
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
        body: { paused },
        ...signalOf(signal),
        decode: objectWhere<PipelineModel>(hasPipelineShape),
      }),
    startRun: (pipelineId, kind = WorkKind.Capture, signal) =>
      api.post(RegistrationRouteConstants.runs, {
        body: { pipelineId, kind },
        ...signalOf(signal),
        decode: objectWhere<RunModel>(hasRunShape),
      }),
    cancelRun: (id, signal) =>
      api.post(ScfdRoute.runsCancel(id), {
        ...signalOf(signal),
        decode: objectWhere<RunModel>(hasRunShape),
      }),
    listRuns: (pipelineId, signal) =>
      api.get(RegistrationRouteConstants.runs, {
        query: { pipelineId },
        ...signalOf(signal),
        decode: listWhere<RunModel>(hasRunShape),
      }),
    listPostSourceRuns: (postSourceId, query, signal) =>
      api.get(ScfdRoute.postSourcesRuns(postSourceId), {
        query: postSourceRunQuery(query),
        ...signalOf(signal),
        decode: postSourceRunPage,
      }),
    getPostSourceSummary: (postSourceId, signal) =>
      api.get(ScfdRoute.postSourcesSummary(postSourceId), {
        ...signalOf(signal),
        decode: postSourceSummary,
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
    listPostSourceOverview: (signal) =>
      api.get(RegistrationRouteConstants.postSourceOverview, {
        ...signalOf(signal),
        decode: postSourceOverviews,
      }),
    listPostPublishers: (signal) =>
      api.get(RegistrationRouteConstants.postPublishers, {
        ...signalOf(signal),
        decode: list<PostPublisherModel>,
      }),
    createPostPublisher: (body, signal) =>
      api.post(RegistrationRouteConstants.postPublishers, {
        body: { ...body, description: body.description ?? null },
        ...signalOf(signal),
        decode: object<PostPublisherModel>,
      }),
    listPostSourceCatalog: (signal) =>
      api.get(RegistrationRouteConstants.postSourceCatalog, { ...signalOf(signal), decode: catalogEntries }),
    setCatalogPostSourceTurnedOn: (key, turnedOn, signal) =>
      api.put(ScfdRoute.postSourcesCatalogItem(key), {
        body: { turnedOn },
        ...signalOf(signal),
        decode: catalogEntry,
      }),
    updatePostSource: (postSourceId, body, signal) =>
      api.put(ScfdRoute.postSourcesItem(postSourceId), {
        body,
        ...signalOf(signal),
        decode: object<PostSourceModel>,
      }),
    setPostSourceReading: (postSourceId, body, signal) =>
      api.put(ScfdRoute.postSourcesReading(postSourceId), {
        body,
        ...signalOf(signal),
        decode: object<PostSourceHealthModel>,
      }),
    listPostSourcePosts: (postSourceId, limit = DefaultPostSourcePostsLimit, signal) =>
      api.get(ScfdRoute.postSourcesPosts(postSourceId), {
        query: { limit: String(limit) },
        ...signalOf(signal),
        decode: keyed<PostSourcePostModel>('postId'),
      }),
    queryPostSourcePosts: (postSourceId, body, signal) =>
      api.post(ScfdRoute.postSourcesPostsQuery(postSourceId), {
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
    queryPostSourceProcessed: (postSourceId, body, signal) =>
      api.post(ScfdRoute.postSourcesProcessedQuery(postSourceId), {
        body,
        ...signalOf(signal),
        decode: processedPage,
      }),
    getPostSourceProcessedPost: (postSourceId, postId, signal) =>
      api.get(ScfdRoute.postSourcesProcessedItem(postSourceId, postId), {
        ...signalOf(signal),
        decode: processedDetails,
      }),
    listPostProcessing: (postId, signal, postSourceId) =>
      api.get(ScfdRoute.postsProcessing(postId), {
        query: { ...(postSourceId ? { postSourceId } : {}), limit: '50' },
        ...signalOf(signal),
        decode: list<PostProcessingModel>,
      }),
  };
}
