import type { AiFailureReasonType, ProcessingPassType } from './WireVocabularies';

/** Mirrors `PostRerunStatusModel`, `GET api/processing/reruns/{runId}`: a re-run and what the queues still hold of it. */
export interface PostRerunStatusModel {
  readonly runId: string;
  /** `posts`, `sources` or `all`. */
  readonly scope: string;
  /** The use cases re-run. */
  readonly useCases: readonly ProcessingPassType[];
  readonly promptBefore?: number;
  readonly sinceUtc?: string;
  readonly requestedBy?: string;
  readonly createdAtUtc: string;
  /** The counts the run queued with, by use case. */
  readonly requested: Readonly<Record<string, PostRerunCounts>>;
  /** The run's rows still queued, by work kind: a use case, or a pass that follows one. */
  readonly remaining: Readonly<Record<string, PostRerunProgress>>;
  /** Whether the queues hold nothing of the run any more; a parked row keeps it `false`. */
  readonly isDone: boolean;
}

/** Mirrors `PostRerunCounts`: one use case's share of a re-run. */
export interface PostRerunCounts {
  readonly queued: number;
  /** The posts left out: manual, in-flight and not-eligible ones together. */
  readonly skipped: number;
  readonly manual: number;
  readonly inFlight: number;
  readonly notEligible: number;
  /** The posts refused because a source supplying their title or text is `off`. */
  readonly refused: number;
  readonly model?: string;
  readonly costPerPostMicroUsd?: number;
  /** How many posts the cost per post averages. */
  readonly costBasis: number;
  readonly estimatedCostMicroUsd?: number;
}

/** Mirrors `PostRerunProgress`: one work kind's rows of a run still in the queue. */
export interface PostRerunProgress {
  readonly waiting: number;
  readonly running: number;
  /** The rows whose last attempt failed and that retry after their delay; parked ones are not among them. */
  readonly retrying: number;
  /** The most frequent last errors of the retrying rows, by code. */
  readonly errors: Readonly<Record<string, number>>;
  /** The rows given up after repeated failures, until a post edit or a new run queues them. */
  readonly parked: number;
  /** The parked posts, the longest queued first, 50 at most. */
  readonly parkedPosts: readonly PostRerunParkedPost[];
}

/** Mirrors `PostRerunParkedPost`: a post whose pass was given up. */
export interface PostRerunParkedPost {
  readonly postId: string;
  /** The attempts that failed before the pass was given up. */
  readonly failureCount: number;
  /** The last attempt's reason. */
  readonly reason: AiFailureReasonType;
}
