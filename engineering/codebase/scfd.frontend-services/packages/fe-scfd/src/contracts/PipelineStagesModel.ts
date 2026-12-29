import type { RunModel } from './EngineModels';
import type { ScheduleModel } from './PipelineModel';
import type { RunAttemptOutcomeType } from './WireVocabularies';

/** Defines the pipeline stage kind. */
export const PipelineStageKind = {
  /** Refers to the post preview capture kind. */
  PostPreviewCapture: 'postPreviewCapture',
  /** Refers to the post follow up capture kind. */
  PostFollowUpCapture: 'postFollowUpCapture',
  /** Refers to the post content processing kind. */
  PostContentProcessing: 'postContentProcessing',
} as const;

export type PipelineStageKind = (typeof PipelineStageKind)[keyof typeof PipelineStageKind];
/** Defines the discovery state. */
export const DiscoveryStatus = {
  /** Refers to the pending state. */
  Pending: 'pending',
  /** Refers to the captured state. */
  Captured: 'captured',
  /** Refers to the failed state. */
  Failed: 'failed',
  /** Refers to the gone state. */
  Gone: 'gone',
} as const;

export type DiscoveryStatus = (typeof DiscoveryStatus)[keyof typeof DiscoveryStatus];
/** Defines how a Post Preview Capture stage walks its catalog: at its cursor, in full, or until a page adds nothing. */
export const DiscoveryWalkType = {
  /** Refers to the resume walk. */
  Resume: 'resume',
  /** Refers to the full walk. */
  Full: 'full',
  /** Refers to the new walk. */
  New: 'new',
} as const;

export type DiscoveryWalkType = (typeof DiscoveryWalkType)[keyof typeof DiscoveryWalkType];

export interface PipelineStageOptions {
  /** The number of items in a batch for Post FollowUp Capture or Post Content Processing. */
  readonly batchSize: number;
  /** Post Preview Capture rows only; absent means `resume`. */
  readonly walkType?: DiscoveryWalkType;
  /** The gap in ms between request starts for Post Preview or FollowUp Capture; omit it for the host's pace. */
  readonly gapMs?: number;
  /** The number of items a Post FollowUp Capture run fetches at once. Omit it to fetch one at a time. */
  readonly parallel?: number;
  readonly isDisabled?: boolean;
  readonly startsOn?: string;
  readonly titleContains?: string;
  readonly publishedSinceUtc?: string;
  readonly processor?: string;
  readonly model?: string;
  /** The published prompt version selected for this processor. */
  readonly promptVersion?: number;
}

/** What the server accepts in a stage's settings; the console holds no copy of its own. */
export interface PipelineStageLimits {
  /** The most posts a batch may hold; absent on a stage without a batch setting. */
  readonly maxBatchSize?: number;
  readonly minIntervalSeconds: number;
  readonly maxGapMs: number;
  readonly maxParallel: number;
  readonly maxTitleFilterLength: number;
  readonly maxModelLength: number;
}

export interface PipelineStageModel {
  /** Why the selected processor cannot run yet; configuration remains editable. */
  readonly readinessError?: string | null;
  readonly type: PipelineStageKind;
  readonly catalog?: { readonly label: string; readonly url: string; readonly key?: string };
  readonly isAvailable: boolean;
  readonly schedule?: ScheduleModel;
  readonly options: PipelineStageOptions;
  readonly limits: PipelineStageLimits;
  /** Post Preview Capture: open catalog pages; Post FollowUp Capture: discovered items queued for a details capture. */
  readonly pending?: number;
  /** Post FollowUp Capture only: discovered items whose details capture failed, the parked ones included. */
  readonly failed?: number;
  readonly runs: readonly RunModel[];
  readonly operationKeys?: readonly string[];
  readonly processorKeys?: readonly string[];
  /** The server's display name for each key in `processorKeys`; the console shows the key when one is missing. */
  readonly processorLabels?: Readonly<Record<string, string>>;
}

export interface PipelineDiscoveryModel {
  readonly id: string;
  readonly externalKey: string;
  readonly url: string;
  readonly title?: string;
  readonly publishedAtUtc?: string;
  readonly lastSeenAtUtc: string;
  readonly catalogUrl: string;
  readonly status: DiscoveryStatus;
  readonly nextDetailAtUtc: string;
  readonly postId?: string;
  readonly nativeFields?: Readonly<Record<string, unknown>>;
}

export interface RunAttemptModel {
  readonly workItemId: string;
  readonly step: string;
  readonly target: string;
  readonly attempt: number;
  readonly startedAtUtc: string;
  readonly finishedAtUtc?: string;
  readonly outcomeType?: RunAttemptOutcomeType;
  readonly message?: string;
  readonly retryAtUtc?: string;
  readonly httpStatus?: number;
  readonly discovered: number;
  readonly operations?: readonly RunOperationModel[];
  /** The listing the attempted item was queued for, absent when none was recorded. */
  readonly sectionUrl?: string;
  /** The category row of that listing, when it is the one the run selected. */
  readonly categoryId?: string;
  /** The category path the ad's own page named, which may differ from the one asked for. */
  readonly observedCategoryPath?: string;
}

/** Defines how an operation of a run ended. */
export const StepOperationStatus = {
  /** Refers to the completed status. */
  Completed: 'completed',
  /** Refers to the failed status. */
  Failed: 'failed',
  /** Refers to the skipped status. */
  Skipped: 'skipped',
  /** Refers to the interrupted status. */
  Interrupted: 'interrupted',
} as const;

export type StepOperationStatus = (typeof StepOperationStatus)[keyof typeof StepOperationStatus];

/** A single recorded operation inside a page, listing, or saved-capture attempt. */
export interface RunOperationModel {
  readonly key: string;
  readonly startedAtUtc: string;
  readonly finishedAtUtc?: string;
  readonly result?: {
    readonly status: StepOperationStatus;
    readonly input?: number;
    readonly output?: number;
    readonly message?: string;
    readonly httpStatus?: number;
  };
}

/** What one step of a run did, over the operations of every attempt. */
export interface RunStepModel {
  readonly key: string;
  readonly completed: number;
  readonly failed: number;
  readonly skipped: number;
  readonly running: number;
  /** The operations cut off, those an ended attempt left open included. */
  readonly interrupted: number;
  /** The items that went in, absent when no operation measured it. */
  readonly input?: number;
  /** The items that came out, absent when no operation measured it. */
  readonly output?: number;
  /** The durations of the ended operations added up, in ISO 8601 (`PT1.5S`). */
  readonly elapsed: string;
  readonly startedAtUtc: string;
  /** When the last operation ended, absent while one runs. */
  readonly finishedAtUtc?: string;
}
