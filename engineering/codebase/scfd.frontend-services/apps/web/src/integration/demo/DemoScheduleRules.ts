import {
  PipelineStageKind,
  ScheduleModeType,
  WorkType,
  type PipelineStageLimits,
  type ScheduleModel,
} from '@wod-sdk-beta/fe-scfd/contracts';
import type { DemoFieldError } from './DemoProblem';

/** The capture processors the demo registers, by key. */
export const DemoProcessors = ['saved-reading@1', 'rental-terms@2'] as const;

/** The processor a stage runs when it names none; it calls no model. @internal */
const DefaultProcessor = 'saved-reading@1';

/** An ISO-8601 duration of days, hours, minutes and seconds. @internal */
const Duration = /^P(?:(\d+)D)?(?:T(?:(\d+)H)?(?:(\d+)M)?(?:(\d+)S)?)?$/;

/** @internal */
const SharedLimits = {
  minIntervalSeconds: 300,
  maxGapMs: 60_000,
  maxParallel: 16,
  maxTitleFilterLength: 200,
  maxModelLength: 100,
};

/** What each stage's settings accept, as the service publishes it. */
export const DemoStageLimits: Readonly<Record<PipelineStageKind, PipelineStageLimits>> = {
  [PipelineStageKind.PostPreviewCapture]: SharedLimits,
  [PipelineStageKind.PostFollowUpCapture]: { ...SharedLimits, maxBatchSize: 500, minIntervalSeconds: 15 },
  [PipelineStageKind.PostContentProcessing]: { ...SharedLimits, maxBatchSize: 2000 },
};

/** The seconds an ISO-8601 interval lasts; 0 for one the demo cannot read. */
export function secondsOf(every?: string) {
  const [, days, hours, minutes, seconds] = every?.match(Duration) ?? [];
  return Number(days ?? 0) * 86_400 + Number(hours ?? 0) * 3600 + Number(minutes ?? 0) * 60 + Number(seconds ?? 0);
}

/** A schedule row as a request declares it. */
export type DemoScheduleDeclaration = Omit<ScheduleModel, 'id'>;

/** Why the service refuses one row's interval, longest interval or cron. @internal */
function cadenceErrors({ type, modeType, every, maxEvery, cron }: DemoScheduleDeclaration): DemoFieldError[] {
  const errors: DemoFieldError[] = [];
  const isFollowUp = type === WorkType.PostFollowUpCapture;
  const least = (isFollowUp ? DemoStageLimits[type] : SharedLimits).minIntervalSeconds;
  const isTooShort = secondsOf(every) < least;
  const floor = { MinMinutes: Math.floor(least / 60), MinSeconds: least };
  if (modeType === ScheduleModeType.Interval) {
    if (isTooShort)
      errors.push({
        property: 'every',
        key: isFollowUp ? 'schedules.follow_up_interval_too_short' : 'schedules.interval_too_short',
        params: floor,
      });
    if (cron) errors.push({ property: 'cron', key: 'schedules.interval_with_cron' });
  }
  if (modeType === ScheduleModeType.Cron) {
    if (![5, 6].includes((cron ?? '').split(' ').filter(Boolean).length))
      errors.push({ property: 'cron', key: 'schedules.cron_fields_missing' });
    if (every) errors.push({ property: 'every', key: 'schedules.cron_with_interval' });
  }
  if (modeType === ScheduleModeType.Adaptive) {
    if (isTooShort)
      errors.push({
        property: 'every',
        key: isFollowUp ? 'schedules.follow_up_adaptive_interval_too_short' : 'schedules.adaptive_interval_too_short',
        params: floor,
      });
    if (secondsOf(maxEvery) < secondsOf(every))
      errors.push({ property: 'maxEvery', key: 'schedules.adaptive_range_inverted' });
  }
  return errors;
}

/** Why the service refuses one row's stage settings. @internal */
function stageErrors({ type, stage }: DemoScheduleDeclaration): DemoFieldError[] {
  const errors: DemoFieldError[] = [];
  if (!stage || !(type in DemoStageLimits)) return errors;
  const kind = type as PipelineStageKind;
  const { maxBatchSize, maxGapMs, maxParallel } = DemoStageLimits[kind];
  const hold = (field: 'batchSize' | 'gapMs' | 'parallel', From: number, To: number, key: DemoFieldError['key']) => {
    const value = stage[field];
    if (value !== undefined && (value < From || value > To))
      errors.push({ property: `stage.${field}`, key, params: { From, To } });
  };
  if (maxBatchSize)
    hold(
      'batchSize',
      1,
      maxBatchSize,
      kind === PipelineStageKind.PostFollowUpCapture
        ? 'schedules.follow_up_batch_out_of_range'
        : 'schedules.processing_batch_out_of_range',
    );
  hold('gapMs', 0, maxGapMs, 'schedules.gap_out_of_range');
  hold('parallel', 1, maxParallel, 'schedules.parallel_out_of_range');
  const processor = stage.processor ?? DefaultProcessor;
  if (!(DemoProcessors as readonly string[]).includes(processor))
    errors.push({ property: 'stage.processor', key: 'schedules.processor_unknown' });
  if (processor === DefaultProcessor)
    for (const field of ['model', 'promptVersion'] as const)
      if (stage[field]) errors.push({ property: `stage.${field}`, key: 'schedules.model_unused' });
  return errors;
}

/** Why the service refuses one schedule row, by the row's own fields. */
export const scheduleErrors = (row: DemoScheduleDeclaration): DemoFieldError[] => [
  ...cadenceErrors(row),
  ...stageErrors(row),
];

/** Whether the rows collect a section both ways: by capture, and by its two capture stages. */
export function hasPathsConflict(rows: readonly DemoScheduleDeclaration[]) {
  const runs = (type: WorkType) =>
    rows.some(
      (row) => row.type === type && row.isEnabled && row.modeType !== ScheduleModeType.Manual && !row.stage?.isDisabled,
    );
  return runs(WorkType.Capture) && (runs(WorkType.PostPreviewCapture) || runs(WorkType.PostFollowUpCapture));
}

/** Why the service refuses a pipeline's schedule rows, by their paths in the request; empty when it takes them. */
export function pipelineScheduleErrors(rows: readonly DemoScheduleDeclaration[]): DemoFieldError[] {
  const errors = rows.flatMap((row, index) =>
    scheduleErrors(row).map((error) => ({ ...error, property: `schedules[${index}].${error.property}` })),
  );
  rows.forEach((row, index) => {
    if (rows.findIndex((other) => other.type === row.type) < index)
      errors.push({ property: `schedules[${index}].type`, key: 'schedules.type_repeated', params: { Type: row.type } });
  });
  if (hasPathsConflict(rows)) errors.push({ property: 'schedules', key: 'pipelines.schedule_paths_conflict' });
  return errors;
}
