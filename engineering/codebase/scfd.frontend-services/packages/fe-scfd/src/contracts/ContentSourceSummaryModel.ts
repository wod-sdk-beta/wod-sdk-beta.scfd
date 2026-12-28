import type { PipelineStageKind } from './PipelineStagesModel';
import type { ContentSourcePostFollowUpCaptureModel } from './ContentSourceOverviewModel';
import type { FetchOutcomeType } from './WireVocabularies';

/** Mirrors `ContentSourceSummaryModel`: what a source's Overview reads — stages, what needs the operator, its days. */
export interface ContentSourceSummaryModel {
  readonly contentSourceId: string;
  /** Sections with at least one available stage, in the overview's section order. */
  readonly sections: readonly ContentSourceSummarySectionModel[];
  /** Most severe first (danger, then warning), then newest `at` first; empty when nothing needs the operator. */
  readonly attention: readonly ContentSourceAttentionModel[];
  /** UTC days with any run or new post over the last 371 days (53 weeks), oldest first; empty days are omitted. */
  readonly days: readonly ContentSourceDayActivityModel[];
}

/** Mirrors `ContentSourceSummarySectionModel`: one section and its stages, now and next. */
export interface ContentSourceSummarySectionModel {
  readonly pipelineId: string;
  readonly name: string;
  readonly url?: string;
  /** Products following this section; 0 when none. */
  readonly subscribers: number;
  readonly stages: readonly ContentSourceStageSummaryModel[];
}

/** Defines how a stage is driven. */
export const ContentSourceStageModeType = {
  /** Refers to the scheduled mode. */
  Scheduled: 'scheduled',
  /** Refers to the on demand mode. */
  OnDemand: 'onDemand',
} as const;

export type ContentSourceStageModeType = (typeof ContentSourceStageModeType)[keyof typeof ContentSourceStageModeType];

/** Mirrors `ContentSourceStageSummaryModel`: one stage's last result, its active run and its next run. */
export interface ContentSourceStageSummaryModel {
  readonly type: PipelineStageKind;
  /** `scheduled` when an enabled schedule drives the stage, `onDemand` otherwise. */
  readonly modeType: ContentSourceStageModeType;
  /** The enabled schedule's interval. Omitted on demand. */
  readonly every?: string;
  /** The stage's newest finished run (completed, partial, failed, cancelled, interrupted). */
  readonly lastRun?: ContentSourcePostFollowUpCaptureModel;
  /** The stage's queued, running or paused run. */
  readonly activeRun?: ContentSourcePostFollowUpCaptureModel;
  readonly nextDueAt?: string;
  /** `nextDueAt` lies more than one `every` interval in the past. */
  readonly isOverdue: boolean;
  /** Post FollowUp Capture stage: discovered items queued for a details capture. */
  readonly pending?: number;
  /** Post FollowUp Capture stage: discovered items whose details capture failed, the parked ones included. */
  readonly failed?: number;
}

/** Defines how urgent an attention row is: a warning, or a danger. */
export const ContentSourceAttentionSeverityLevel = {
  /** Refers to the warning severity. */
  Warning: 'warning',
  /** Refers to the danger severity. */
  Danger: 'danger',
} as const;

export type ContentSourceAttentionSeverityLevel =
  (typeof ContentSourceAttentionSeverityLevel)[keyof typeof ContentSourceAttentionSeverityLevel];

/** Defines what a row of the Overview's attention list is about. */
export const ContentSourceAttentionType = {
  /** Refers to the stage failed kind. */
  StageFailed: 'stageFailed',
  /** Refers to the backlog kind. */
  Backlog: 'backlog',
  /** Refers to the consecutive failures kind. */
  ConsecutiveFailures: 'consecutiveFailures',
  /** Refers to the host paused kind. */
  HostPaused: 'hostPaused',
  /** Refers to the refusal kind. */
  Refusal: 'refusal',
  /** Refers to the runs need attention kind. */
  RunsNeedAttention: 'runsNeedAttention',
  /** Refers to the worker off kind. */
  WorkerOff: 'workerOff',
} as const;

export type ContentSourceAttentionType = (typeof ContentSourceAttentionType)[keyof typeof ContentSourceAttentionType];

/** Mirrors `ContentSourceAttentionModel`: one problem that needs the operator. */
export interface ContentSourceAttentionModel {
  readonly type: ContentSourceAttentionType;
  readonly severityLevel: ContentSourceAttentionSeverityLevel;
  readonly pipelineId?: string;
  readonly stageType?: PipelineStageKind;
  /** When the problem happened or was last seen. */
  readonly at?: string;
  readonly count?: number;
  readonly reasonType?: FetchOutcomeType;
}

/** Mirrors `ContentSourceDayActivityModel`: one UTC day's runs and new posts. */
export interface ContentSourceDayActivityModel {
  /** The UTC day the activity covers. */
  readonly day: string;
  /** Finished runs that day per stage kind; a kind with none is omitted. */
  readonly runs: Readonly<Partial<Record<PipelineStageKind, number>>>;
  /** Runs that day that failed. */
  readonly failed: number;
  /** Links first seen that day (`scfd.post_links.first_seen_at`). */
  readonly newPosts: number;
}
