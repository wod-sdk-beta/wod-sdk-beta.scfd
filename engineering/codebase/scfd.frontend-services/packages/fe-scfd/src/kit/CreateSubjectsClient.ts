import { ApiFailureFactory, createApiClient, type ApiFailure } from '@wow-two-beta/fe/foundation/http';
import { ResultExtensions, type Result } from '@wow-two-beta/fe/foundation/results';
import {
  ApiKeyConstants,
  SubjectRouteConstants,
  type CursorPage,
  type SubjectCalendarEntryModel,
  type SubjectCalendarQuery,
  type SubjectEventModel,
  type SubjectEventsQuery,
  type SubjectPostModel,
  type SubjectPostsQuery,
  type SubjectSearchQuery,
  type SubjectSummaryModel,
  type SubjectTimelineModel,
} from '../contracts';
import type { RegistryClientOptions } from './CreateRegistryClient';

/** The slashes at the end of a base url. @internal */
const TrailingSlashes = /\/+$/;

/**
 * Reads the subjects posts are about — `ISubjectsBroker` over `api/subjects` — inside one container: search, a subject
 * with its occurrences by year, its posts page by page, the calendar of occurrences and the change feed. Every read
 * needs `posts:read`; another tenant's container, or a subject of another container, answers 404.
 */
export interface SubjectsClient {
  /** Finds subjects by name or alias, best first; newest first without `q`. */
  search(
    containerId: string,
    query?: SubjectSearchQuery,
    signal?: AbortSignal,
  ): Promise<Result<readonly SubjectSummaryModel[], ApiFailure>>;
  /** Reads a subject with its occurrences by year; a merged id reads as the subject it went into. */
  get(containerId: string, subjectId: string, signal?: AbortSignal): Promise<Result<SubjectTimelineModel, ApiFailure>>;
  /** Reads one page of a subject's posts from every source, newest posted first. */
  posts(
    containerId: string,
    subjectId: string,
    query?: SubjectPostsQuery,
    signal?: AbortSignal,
  ): Promise<Result<CursorPage<SubjectPostModel>, ApiFailure>>;
  /** Reads the occurrences overlapping a window of up to 366 days, earliest first, predicted ones marked. */
  calendar(
    containerId: string,
    query: SubjectCalendarQuery,
    signal?: AbortSignal,
  ): Promise<Result<readonly SubjectCalendarEntryModel[], ApiFailure>>;
  /** Reads one page of the container's subject change feed. */
  events(
    containerId: string,
    query?: SubjectEventsQuery,
    signal?: AbortSignal,
  ): Promise<Result<CursorPage<SubjectEventModel>, ApiFailure>>;
}

/** Accepts a list whose items carry the string field `key`. @internal */
function keyedList<T>(key: string) {
  return (value: unknown): Result<readonly T[], ApiFailure> =>
    Array.isArray(value) &&
    value.every(
      (item) => item !== null && typeof item === 'object' && typeof (item as Record<string, unknown>)[key] === 'string',
    )
      ? ResultExtensions.ok(value as readonly T[])
      : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Accepts a `{ data, next, hasMore }` page whose items carry the string field `key`. @internal */
function cursorPage<T>(key: string) {
  return (value: unknown): Result<CursorPage<T>, ApiFailure> => {
    const page = value as Partial<CursorPage<T>> | null;
    return page !== null &&
      typeof page === 'object' &&
      keyedList<T>(key)(page.data).ok &&
      typeof page.next === 'string' &&
      typeof page.hasMore === 'boolean'
      ? ResultExtensions.ok(page as CursorPage<T>)
      : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
  };
}

/** Accepts a subject timeline with its years. @internal */
function timeline(value: unknown): Result<SubjectTimelineModel, ApiFailure> {
  const row = value as Partial<SubjectTimelineModel> | null;
  return row !== null &&
    typeof row === 'object' &&
    typeof row.id === 'string' &&
    typeof row.name === 'string' &&
    Array.isArray(row.years)
    ? ResultExtensions.ok(row as SubjectTimelineModel)
    : ResultExtensions.fail(ApiFailureFactory.create('protocol'));
}

/** Drops the query values a caller left out, and turns the rest into strings. @internal */
function compact(values: Readonly<Record<string, string | number | undefined>>): Record<string, string> {
  return Object.fromEntries(
    Object.entries(values)
      .filter(([, value]) => value !== undefined && value !== '')
      .map(([key, value]) => [key, String(value)]),
  );
}

/** Creates the subject reads client for the API at `baseUrl` (same origin by default). */
export function createSubjectsClient(options: RegistryClientOptions = {}): SubjectsClient {
  const api = createApiClient({
    baseUrl: options.baseUrl?.replace(TrailingSlashes, '') ?? '',
    ...(options.apiKey !== undefined ? { defaultHeaders: { [ApiKeyConstants.headerName]: options.apiKey } } : {}),
    ...(options.credentials !== undefined ? { credentials: options.credentials } : {}),
    ...(options.fetch !== undefined ? { fetch: options.fetch } : {}),
    ...(options.scope !== undefined ? { scope: options.scope } : {}),
    ...(options.onUnauthorized !== undefined ? { onUnauthorized: options.onUnauthorized } : {}),
    ...(options.antiforgery !== undefined ? { antiforgery: options.antiforgery } : {}),
    retry: false,
  });
  const root = `/${SubjectRouteConstants.subjects}`;
  const signalOf = (signal?: AbortSignal) => (signal === undefined ? {} : { signal });
  return {
    search: (containerId, query = {}, signal) =>
      api.get(root, {
        query: compact({ containerId, q: query.q?.trim(), type: query.type, domain: query.domain, limit: query.limit }),
        ...signalOf(signal),
        decode: keyedList<SubjectSummaryModel>('id'),
      }),
    get: (containerId, subjectId, signal) =>
      api.get(`${root}/${encodeURIComponent(subjectId)}`, {
        query: { containerId },
        ...signalOf(signal),
        decode: timeline,
      }),
    posts: (containerId, subjectId, query = {}, signal) =>
      api.get(`${root}/${encodeURIComponent(subjectId)}/${SubjectRouteConstants.posts}`, {
        query: compact({ containerId, year: query.year, role: query.role, limit: query.limit, cursor: query.cursor }),
        ...signalOf(signal),
        decode: cursorPage<SubjectPostModel>('postId'),
      }),
    calendar: (containerId, query, signal) =>
      api.get(`${root}/${SubjectRouteConstants.calendar}`, {
        query: compact({ containerId, from: query.from, to: query.to, domain: query.domain, type: query.type }),
        ...signalOf(signal),
        decode: keyedList<SubjectCalendarEntryModel>('subjectId'),
      }),
    events: (containerId, query = {}, signal) =>
      api.get(`${root}/${SubjectRouteConstants.events}`, {
        query: compact({
          containerId,
          cursor: query.cursor,
          limit: query.limit,
          type: query.type,
          domain: query.domain,
        }),
        ...signalOf(signal),
        decode: cursorPage<SubjectEventModel>('eventId'),
      }),
  };
}
