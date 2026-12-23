import type {
  AiModeType,
  PipelinePauseReasonType,
  PipelineStatus,
  ScheduleModeType,
  WorkType,
} from './RegistrationEnums';
import type { PipelineStageOptions } from './PipelineStagesModel';
import type { FetchOutcomeType } from './WireVocabularies';

/** Represents a pipeline's schedule. */
export interface ScheduleModel {
  readonly id: string;
  readonly type: WorkType;
  readonly modeType: ScheduleModeType;
  readonly every?: string;
  readonly maxEvery?: string;
  readonly cron?: string;
  readonly timeZone: string;
  readonly window?: { readonly start: string; readonly end: string };
  readonly isEnabled: boolean;
  readonly nextDueAtUtc?: string;
  /** When an operator turned the schedule off (UTC); absent when no operator did. */
  readonly turnedOffAtUtc?: string;
  readonly stage?: PipelineStageOptions;
}

/** Replaces the saved target and cadence; run history and source identity remain intact. */
export interface PipelineUpdate {
  readonly name?: string;
  readonly scope: PipelineModel['scope'];
  readonly schedules: readonly Omit<ScheduleModel, 'id' | 'nextDueAtUtc' | 'turnedOffAtUtc'>[];
  /** Only supplied values change; omitted values keep their saved limits. */
  readonly limits?: Pick<PipelineLimits, 'maxPages' | 'pageSize' | 'maxItems'>;
}

/** Stored run bounds; adapters may impose narrower ranges through their scope schema. */
export interface PipelineLimits {
  readonly maxPages?: number;
  readonly pageSize?: number;
  readonly maxItems?: number;
  readonly [key: string]: number | string | undefined;
}

/** Mirrors `PipelineAutoOffModel`: the turn-off of a pipeline's collecting schedules after failed runs in a row. */
export interface PipelineAutoOffModel {
  /** When the schedules turned off (UTC). */
  readonly atUtc: string;
  /** The run that reached the count. */
  readonly runId: string;
  /** The failed runs in a row it took. */
  readonly failures: number;
  /** That run's fetch outcome (`blocked`, `challenge`, `rateLimited`, `networkError`, ...) when it had one. */
  readonly reasonType?: FetchOutcomeType;
}

/** Mirrors `PipelineModel`: a standing collection of a source, identified by source and scope key. */
export interface PipelineModel {
  readonly id: string;
  readonly contentSourceId: string;
  /** `*` for the whole source. */
  readonly scopeKey: string;
  readonly scope: {
    readonly url?: string;
    readonly isRestrictedToPath?: boolean;
    readonly parameters: Readonly<Record<string, string>>;
  };
  readonly name?: string;
  /** The declared target the pipeline collects; absent for one no plan declared. */
  readonly targetKey?: string;
  readonly status: PipelineStatus;
  readonly pauseReasonType?: PipelinePauseReasonType;
  readonly isPinned: boolean;
  readonly aiModeType: AiModeType;
  readonly limits: PipelineLimits;
  readonly steps: Readonly<Record<string, Readonly<Record<string, unknown>>>>;
  readonly schedules: readonly ScheduleModel[];
  /** The turn-off in force; absent when none. */
  readonly autoOff?: PipelineAutoOffModel;
  readonly createdAtUtc: string;
}
