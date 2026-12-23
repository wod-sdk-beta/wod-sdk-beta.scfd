import { ScheduleModeType, WorkType, type ScheduleModel } from '@wod-sdk-beta/fe-scfd/contracts';

/** The capture processors the demo registers, by key, with the names a person picks them by. */
export const DemoProcessors: Readonly<Record<string, string>> = {
  'saved-reading@1': 'Saved reading',
  'rental-terms@2': 'Rental terms',
};

/** The processor a stage runs when it names none; it calls no model. @internal */
const DefaultProcessor = 'saved-reading@1';

/** An ISO-8601 duration of days, hours, minutes and seconds. @internal */
const Duration = /^P(?:(\d+)D)?(?:T(?:(\d+)H)?(?:(\d+)M)?(?:(\d+)S)?)?$/;

/** The shortest interval of a schedule, and of a Post FollowUp Capture one (seconds). @internal */
const MinIntervalSeconds = 300;
/** @internal */
const MinFollowUpIntervalSeconds = 15;

/** The seconds an ISO-8601 interval lasts; 0 for one the demo cannot read. */
export function secondsOf(every?: string) {
  const [, days, hours, minutes, seconds] = every?.match(Duration) ?? [];
  return Number(days ?? 0) * 86_400 + Number(hours ?? 0) * 3600 + Number(minutes ?? 0) * 60 + Number(seconds ?? 0);
}

/** A schedule row as a request declares it. */
export type DemoScheduleDeclaration = Omit<ScheduleModel, 'id'>;

/** Why the service refuses one row's mode, interval or cron. @internal */
function specProblem({ type, modeType, every, maxEvery, cron }: DemoScheduleDeclaration): string | undefined {
  const isFollowUp = type === WorkType.PostFollowUpCapture;
  const isTooShort = secondsOf(every) < (isFollowUp ? MinFollowUpIntervalSeconds : MinIntervalSeconds);
  if (modeType === ScheduleModeType.Interval) {
    if (isTooShort)
      return isFollowUp
        ? 'A Post FollowUp Capture interval schedule runs every 15 seconds or more.'
        : 'An interval schedule runs every 5 minutes or more.';
    if (cron) return 'An interval schedule takes no cron expression.';
  }
  if (modeType === ScheduleModeType.Cron) {
    if (![5, 6].includes((cron ?? '').split(' ').filter(Boolean).length))
      return 'A cron schedule needs a five- or six-field cron expression.';
    if (every) return 'A cron schedule takes no interval.';
  }
  if (modeType === ScheduleModeType.Adaptive && (isTooShort || secondsOf(maxEvery) < secondsOf(every)))
    return `An adaptive schedule needs a shortest interval of at least ${isFollowUp ? 'fifteen seconds' : 'five minutes'} and a longest at or above it.`;
  return undefined;
}

/** Why the service refuses a pipeline's schedule rows, in its words; `undefined` when it takes them. */
export function scheduleProblem(rows: readonly DemoScheduleDeclaration[]): string | undefined {
  const kinds = new Set<WorkType>();
  for (const row of rows) {
    if (kinds.has(row.type)) return `A pipeline holds one schedule row per kind; '${row.type}' repeats.`;
    kinds.add(row.type);
    const problem = specProblem(row);
    if (problem) return problem;
    const processor = row.stage?.processor ?? DefaultProcessor;
    if (!Object.hasOwn(DemoProcessors, processor)) return 'Select a registered capture processor.';
    if (processor === DefaultProcessor && (row.stage?.model || row.stage?.promptVersion))
      return 'The saved-reading processor does not use a model; select a model processor.';
  }
  const runs = (type: WorkType) =>
    rows.some(
      (row) => row.type === type && row.isEnabled && row.modeType !== ScheduleModeType.Manual && !row.stage?.isDisabled,
    );
  return runs(WorkType.Capture) && (runs(WorkType.PostPreviewCapture) || runs(WorkType.PostFollowUpCapture))
    ? 'A section runs either capture or the Post Preview Capture and Post FollowUp Capture stages.'
    : undefined;
}
