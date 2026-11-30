import type { PipelineStageKind } from './PipelineStagesModel';
import type { SourcePostFollowUpCaptureModel } from './SourceOverviewModel';

/** Mirrors `SourceSummaryModel`: what a source's Overview reads — its sections' stages, what needs the operator, its days. */
export interface SourceSummaryModel {
  readonly sourceId: string;
  /** Sections with at least one available stage, in the overview's section order. */
  readonly sections: readonly SourceSummarySectionModel[];
  /** Most severe first (danger, then warning), then newest `at` first; empty when nothing needs the operator. */
  readonly attention: readonly SourceAttentionModel[];
  /** UTC days with any run or new post over the last 371 days (53 weeks), oldest first; days with nothing are omitted. */
  readonly days: readonly SourceDayActivityModel[];
}

/** Mirrors `SourceSummarySectionModel`: one section and its stages, now and next. */
export interface SourceSummarySectionModel {
  readonly pipelineId: string;
  readonly name: string;
  readonly url?: string;
  /** Products following this section; 0 when none. */
  readonly subscribers: number;
  readonly stages: readonly SourceStageSummaryModel[];
}

/** Mirrors `SourceStageSummaryModel`: one stage's last result, its active run and its next run. */
export interface SourceStageSummaryModel {
  readonly kind: PipelineStageKind;
  /** `scheduled` when an enabled schedule drives the stage, `onDemand` otherwise. */
  readonly mode: 'scheduled' | 'onDemand';
  /** ISO-8601 interval of the enabled schedule (`PT5M`); omitted on demand. */
  readonly every?: string;
  /** The stage's newest finished run (completed, partial, failed, cancelled, interrupted). */
  readonly lastRun?: SourcePostFollowUpCaptureModel;
  /** The stage's queued, running or paused run. */
  readonly activeRun?: SourcePostFollowUpCaptureModel;
  readonly nextDueAt?: string;
  /** `nextDueAt` lies more than one `every` interval in the past. */
  readonly overdue: boolean;
  /** Post FollowUp Capture stage: discovered items queued for a details capture. */
  readonly pending?: number;
  /** Post FollowUp Capture stage: discovered items whose details capture failed, the parked ones included. */
  readonly failed?: number;
}

/** What a row of the Overview's attention list is about. */
export type SourceAttentionKind =
  /** A stage's lastRun failed (danger); a cancelled or interrupted run raises none. */
  | 'stageFailed'
  /** A Post FollowUp Capture stage has pending + failed > 0 and its lastRun is not completed/partial (warning); count is that total. */
  | 'backlog'
  /** `health.consecutiveFailures`: warning from 1, danger from 3. */
  | 'consecutiveFailures'
  /** `health.pausedUntil` in the future (warning), reason = pauseReason. */
  | 'hostPaused'
  /** `health.lastRefusal` newer than `lastSuccessfulPostFollowUpCapture.at` (danger). */
  | 'refusal'
  /** Runs with NeedsAttention in the last 7 days (warning), count. */
  | 'runsNeedAttention';

/** Mirrors `SourceAttentionModel`: one problem that needs the operator. */
export interface SourceAttentionModel {
  readonly kind: SourceAttentionKind;
  readonly severity: 'warning' | 'danger';
  readonly pipelineId?: string;
  readonly stageKind?: PipelineStageKind;
  /** When the problem happened or was last seen. */
  readonly at?: string;
  readonly count?: number;
  readonly reason?: string;
}

/** Mirrors `SourceDayActivityModel`: one UTC day's runs and new posts. */
export interface SourceDayActivityModel {
  /** `YYYY-MM-DD`, UTC. */
  readonly day: string;
  /** Finished runs that day per stage kind; a kind with none is omitted. */
  readonly runs: Readonly<Partial<Record<PipelineStageKind, number>>>;
  /** Runs that day that failed. */
  readonly failed: number;
  /** Links first seen that day (`scfd.post_links.first_seen_at`). */
  readonly newPosts: number;
}
