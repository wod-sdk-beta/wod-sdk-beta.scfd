import type { IHasTotalCount, TokenPage } from '@wow-two-beta/fe/foundation/http';
import type { RunModel } from './EngineModels';

/**
 * Mirrors `PostSourceRunQuery`: one keyset page of the runs of every pipeline of a source, newest queued first. Wire names
 * follow the be SDK's token paging (`pageToken`, `pageSize`); every field is optional.
 */
export interface PostSourceRunQuery {
  /** Keeps one pipeline's runs; absent keeps every pipeline of the source. */
  readonly pipelineId?: string;
  /** `true` keeps the runs that need attention, `false` the others; absent keeps both. */
  readonly isAttentionNeeded?: boolean;
  /**
   * The ISO-8601 instant the half-open range `[from, to)` starts at: keeps the runs that finished at or after it, by
   * `finishedAtUtc`, the time the summary's activity grid buckets its days by. Absent leaves the range open below; either
   * end keeps finished runs only.
   */
  readonly from?: string;
  /** The ISO-8601 instant the range `[from, to)` ends before, excluded; must follow `from` when both are set. */
  readonly to?: string;
  /** The `nextPageToken` of the previous page; absent reads the first page. */
  readonly pageToken?: string;
  /** The page size, clamped by the server to 1–`PostSourceRunLimits.max`; absent takes `PostSourceRunLimits.default`. */
  readonly pageSize?: number;
}

/** Mirrors `PostSourceRunPipelineCount`: one pipeline's runs counted over its whole history. */
export interface PostSourceRunPipelineCount {
  readonly pipelineId: string;
  readonly all: number;
  readonly needsAttention: number;
}

/**
 * Mirrors `PostSourceRunCounts`: a source's runs counted over its whole history, whatever the page's filters. A client that
 * learns of one run's change patches that pipeline's entry and sums again, without a recount.
 */
export interface PostSourceRunCounts {
  readonly all: number;
  readonly needsAttention: number;
  /** Each pipeline of the source, ordered by pipeline id; a pipeline without runs counts zero. */
  readonly pipelines: readonly PostSourceRunPipelineCount[];
}

/**
 * Mirrors `PostSourceRunPage`: the be SDK's token page of runs, newest queued first, with the matching total
 * (`totalCount`) and the source's whole-history `counts`. An absent `nextPageToken` ends the collection.
 */
export type PostSourceRunPage = TokenPage<RunModel> & IHasTotalCount & { readonly counts: PostSourceRunCounts };

/** The page sizes the source runs read serves: `PostSourceRunQuery.DefaultPageSize` and `MaxPageSize`. */
export const PostSourceRunLimits = { default: 30, max: 100 } as const;
