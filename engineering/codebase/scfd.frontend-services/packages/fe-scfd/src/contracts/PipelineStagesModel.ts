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
/** Defines how a Post Preview Capture stage walks its catalog: at its cursor, the whole catalog, or from the first page until a page holds nothing new. */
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
  /** The gap in milliseconds between request starts for Post Preview Capture or Post FollowUp Capture. Omit it to use the host's pace. */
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

export interface PipelineStageModel {
  /** Why the selected processor cannot run yet; configuration remains editable. */
  readonly readinessError?: string | null;
  readonly type: PipelineStageKind;
  readonly catalog?: { readonly label: string; readonly url: string; readonly key?: string };
  readonly isAvailable: boolean;
  readonly schedule?: ScheduleModel;
  readonly options: PipelineStageOptions;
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
}

/** A single recorded operation inside a page, listing, or saved-capture attempt. */
/** Defines how an operation of a run ended. */
export const OperationResultStatus = {
  /** Refers to the completed status. */
  Completed: 'completed',
  /** Refers to the failed status. */
  Failed: 'failed',
  /** Refers to the skipped status. */
  Skipped: 'skipped',
  /** Refers to the interrupted status. */
  Interrupted: 'interrupted',
} as const;

export type OperationResultStatus = (typeof OperationResultStatus)[keyof typeof OperationResultStatus];

export interface RunOperationModel {
  readonly key: string;
  readonly startedAtUtc: string;
  readonly finishedAtUtc?: string;
  readonly result?: {
    readonly status: OperationResultStatus;
    readonly input?: number;
    readonly output?: number;
    readonly message?: string;
    readonly httpStatus?: number;
  };
}
