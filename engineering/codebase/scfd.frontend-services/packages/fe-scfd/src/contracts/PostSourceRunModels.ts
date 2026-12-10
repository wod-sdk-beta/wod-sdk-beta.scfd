import type { IHasTotalCount, TokenPage } from '@wow-two-beta/fe/foundation/http';
import type { RunModel } from './EngineModels';

/** Mirrors `PostSourceRunQuery`: one keyset page of the runs of every pipeline of a source, newest queued first. */
export interface PostSourceRunQuery {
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

/** Mirrors `PostSourceRunPipelineCount`: one pipeline's runs counted over its whole history. */
export interface PostSourceRunPipelineCount {
  readonly pipelineId: string;
  readonly all: number;
  readonly needsAttention: number;
}

/** Mirrors `PostSourceRunCounts`: a source's runs counted over its whole history, whatever the page's filters. */
export interface PostSourceRunCounts {
  readonly all: number;
  readonly needsAttention: number;
  /** Each pipeline of the source, ordered by pipeline id; a pipeline without runs counts zero. */
  readonly pipelines: readonly PostSourceRunPipelineCount[];
}

/** Mirrors `PostSourceRunPage`: the be SDK's token page of runs, with the matching total and whole-history `counts`. */
export type PostSourceRunPage = TokenPage<RunModel> & IHasTotalCount & { readonly counts: PostSourceRunCounts };

/** The page sizes the source runs read serves: `PostSourceRunQuery.DefaultPageSize` and `MaxPageSize`. */
export const PostSourceRunLimits = { default: 30, max: 100 } as const;
