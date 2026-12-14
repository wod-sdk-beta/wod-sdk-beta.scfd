import type { IHasTotalCount, TokenPage } from '@wod-sdk-beta/fe/foundation/http';
import type { RunModel } from './EngineModels';

/** Mirrors `ContentSourceRunQuery`: one keyset page of the runs of every pipeline of a source, newest queued first. */
export interface ContentSourceRunQuery {
  /** Keeps one pipeline's runs; absent keeps every pipeline of the source. */
  readonly pipelineId?: string;
  /** `true` keeps the runs that need attention, `false` the others; absent keeps both. */
  readonly isAttentionNeeded?: boolean;
  /** The inclusive lower bound on run completion time; either bound limits the results to finished runs. */
  readonly from?: string;
  /** The exclusive upper bound on run completion time. Omit it to leave the range open above. */
  readonly to?: string;
  /** The `nextPageToken` of the previous page; absent reads the first page. */
  readonly pageToken?: string;
  /** The requested number of runs per page. */
  readonly pageSize?: number;
}

/** Mirrors `ContentSourceRunPipelineCount`: one pipeline's runs counted over its whole history. */
export interface ContentSourceRunPipelineCount {
  readonly pipelineId: string;
  readonly all: number;
  readonly needsAttention: number;
}

/** Mirrors `ContentSourceRunCounts`: a source's runs counted over its whole history, whatever the page's filters. */
export interface ContentSourceRunCounts {
  readonly all: number;
  readonly needsAttention: number;
  /** Each pipeline of the source, ordered by pipeline id; a pipeline without runs counts zero. */
  readonly pipelines: readonly ContentSourceRunPipelineCount[];
}

/**
 * Mirrors `ContentSourceRunPage`: the be SDK's token page of runs, with the matching total and whole-history `counts`.
 */
export type ContentSourceRunPage = TokenPage<RunModel> & IHasTotalCount & { readonly counts: ContentSourceRunCounts };

/** The page sizes the source runs read serves: `ContentSourceRunQuery.DefaultPageSize` and `MaxPageSize`. */
export const ContentSourceRunLimits = { default: 30, max: 100 } as const;
