import {
  type PipelineAutoOffModel,
  RunTriggerType,
  type ScheduleModel,
  DiscoveryWalkType,
  PipelineStageKind,
  ScheduleModeType,
} from '../../contracts';
import { latencyText } from './ProcessedWords';
import { clockOf, outcomeWords, plural } from './ContentSourceWords';
import { ScheduleRepeat } from './ScheduleRepeat';
import {
  DaysPerWeek,
  MillisecondsPerMinute,
  MillisecondsPerSecond,
  MinutesPerDay,
  MinutesPerHour,
  SecondsPerHour,
  SecondsPerMinute,
  TimeFieldWidth,
} from './TimeUnits';
import { Weekday } from './Weekday';

/** The time of day a new calendar schedule starts at. @internal */
const DefaultCalendarTime = '09:00';

/** The day of the month a new monthly calendar schedule runs on. @internal */
const DefaultMonthDay = '1';

/** A cron the calendar editor can show: minute, hour, day of month, any month, weekdays. @internal */
const CronCalendarRegex = /^(\d{1,2})\s+(\d{1,2})\s+(\*|L|\d{1,2})\s+\*\s+(\*|[0-7](?:,[0-7])*)$/i;

/** A time of day as the editor writes it: `09:30`. @internal */
const TimeOfDayInput = /^([01]\d|2[0-3]):([0-5]\d)$/;

/** A day of a month: 1 to 31. @internal */
const MonthDayInput = /^(?:[1-9]|[12]\d|3[01])$/;

/** A duration written as a clock: `1.02:03:04`. @internal */
const ClockDurationRegex = /^(?:(\d+)\.)?(\d+):(\d+):(\d+(?:\.\d+)?)$/;

/** An ISO-8601 duration of days, hours, minutes and seconds. @internal */
const IsoDayDurationRegex = /^P(?:(\d+)D)?(?:T(?:(\d+)H)?(?:(\d+)M)?(?:(\d+(?:\.\d+)?)S)?)?$/;

/** The last minute of an hour. @internal */
const MaxMinute = 59;

/** The last hour of a day. @internal */
const MaxHour = 23;

/** The cron field that matches every value. @internal */
const CronWildcard = '*';

/** The cron day-of-month field that means the last day. @internal */
const CronLastDay = 'L';

/** The most posts a Post FollowUp Capture batch may hold (posts). @internal */
const PostFollowUpCaptureBatchLimit = 500;

/** The most posts a batch holds when a model processes them (posts). @internal */
const ModelBatchLimit = 20;

/** The most posts a batch holds without a model (posts). @internal */
const DefaultBatchLimit = 100;

/** The shortest interval of a Post FollowUp Capture schedule (seconds). @internal */
const PostFollowUpCaptureMinimumInterval = 15;

/** The shortest interval of every other schedule (seconds). @internal */
const MinimumInterval = 300;

/** What queued a run, in words. */
export const TriggerWords: Record<RunTriggerType, string> = {
  [RunTriggerType.Manual]: 'run now',
  [RunTriggerType.Schedule]: 'schedule',
  [RunTriggerType.Continuation]: 'previous run',
  [RunTriggerType.Join]: 'new subscriber',
  [RunTriggerType.Intake]: 'submission',
  [RunTriggerType.Link]: 'submitted link',
};

/** How long something took, from start to end: `850ms`, `12.3s`, `4m 12s`; nothing until both ends are known. */
export function durationWords(startedAtUtc?: string, finishedAtUtc?: string) {
  if (!startedAtUtc || !finishedAtUtc) return undefined;
  const ms = Date.parse(finishedAtUtc) - Date.parse(startedAtUtc);
  if (!Number.isFinite(ms)) return undefined;
  if (ms < MillisecondsPerMinute) return latencyText(Math.max(0, ms));
  const seconds = Math.round(ms / MillisecondsPerSecond);
  const hours = Math.floor(seconds / SecondsPerHour);
  const minutes = Math.floor((seconds % SecondsPerHour) / SecondsPerMinute);
  return hours ? `${hours}h ${minutes}m` : `${minutes}m ${seconds % SecondsPerMinute}s`;
}

export const Weekdays = [
  { value: Weekday.Monday, label: 'Mon', name: 'Monday' },
  { value: Weekday.Tuesday, label: 'Tue', name: 'Tuesday' },
  { value: Weekday.Wednesday, label: 'Wed', name: 'Wednesday' },
  { value: Weekday.Thursday, label: 'Thu', name: 'Thursday' },
  { value: Weekday.Friday, label: 'Fri', name: 'Friday' },
  { value: Weekday.Saturday, label: 'Sat', name: 'Saturday' },
  { value: Weekday.Sunday, label: 'Sun', name: 'Sunday' },
] as const;

export interface CalendarSchedule {
  repeat: ScheduleRepeat;
  time: string;
  weekdays: number[];
  monthDay: string;
}

export function defaultCalendar(): CalendarSchedule {
  return {
    repeat: ScheduleRepeat.Daily,
    time: DefaultCalendarTime,
    weekdays: [Weekday.Monday],
    monthDay: DefaultMonthDay,
  };
}

/** The calendar fields cover one time of day, selected weekdays, or a day in each month. */
export function readCalendar(cron?: string): CalendarSchedule | undefined {
  const parts = CronCalendarRegex.exec(cron?.trim() ?? '');
  if (!parts) return undefined;
  const [, minute, hour, day, weekdays] = parts;
  if (Number(minute) > MaxMinute || Number(hour) > MaxHour || (day !== CronWildcard && weekdays !== CronWildcard))
    return undefined;
  const calendar = defaultCalendar();
  calendar.time = `${hour!.padStart(TimeFieldWidth, '0')}:${minute!.padStart(TimeFieldWidth, '0')}`;
  if (weekdays !== CronWildcard) {
    calendar.repeat = ScheduleRepeat.Weekly;
    calendar.weekdays = [...new Set(weekdays!.split(',').map((value) => Number(value) % DaysPerWeek))];
  } else if (day !== CronWildcard) {
    calendar.repeat = ScheduleRepeat.Monthly;
    calendar.monthDay = day!.toUpperCase() === CronLastDay ? CronLastDay : String(Number(day));
  }
  return calendar;
}

export function calendarCron(calendar: CalendarSchedule) {
  const time = TimeOfDayInput.exec(calendar.time);
  if (!time) return undefined;
  const minute = Number(time[2]);
  const hour = Number(time[1]);
  const dates = calendar.repeat === ScheduleRepeat.Monthly ? calendar.monthDay : CronWildcard;
  const days =
    calendar.repeat === ScheduleRepeat.Weekly
      ? Weekdays.filter((day) => calendar.weekdays.includes(day.value))
          .map((day) => day.value)
          .join(',')
      : CronWildcard;
  if (!days || (dates !== CronWildcard && dates !== CronLastDay && !MonthDayInput.test(dates))) return undefined;
  return `${minute} ${hour} ${dates} * ${days}`;
}

/** Reads the two duration forms the registry and the editor exchange. */
export function intervalMinutes(value?: string) {
  const count = (part?: string) => Number(part ?? 0);
  const clock = ClockDurationRegex.exec(value ?? '');
  if (clock)
    return (
      count(clock[1]) * MinutesPerDay +
      count(clock[2]) * MinutesPerHour +
      count(clock[3]) +
      count(clock[4]) / SecondsPerMinute
    );
  const iso = IsoDayDurationRegex.exec(value ?? '');
  return iso
    ? count(iso[1]) * MinutesPerDay + count(iso[2]) * MinutesPerHour + count(iso[3]) + count(iso[4]) / SecondsPerMinute
    : undefined;
}

function intervalWords(value?: string) {
  const minutes = intervalMinutes(value);
  if (!minutes) return value ?? '1 hour';
  if (minutes < 1) return `${Math.round(minutes * SecondsPerMinute)} s`;
  if (minutes % MinutesPerDay === 0) return plural(minutes / MinutesPerDay, 'day');
  if (minutes % MinutesPerHour === 0) return plural(minutes / MinutesPerHour, 'hour');
  return `${Number(minutes.toFixed(2))} min`;
}

function calendarWords(schedule: ScheduleModel) {
  const calendar = readCalendar(schedule.cron);
  if (!calendar) return `Custom calendar (${schedule.timeZone})`;
  const repeat =
    calendar.repeat === ScheduleRepeat.Weekly
      ? Weekdays.filter((day) => calendar.weekdays.includes(day.value))
          .map((day) => day.label)
          .join(', ')
      : calendar.repeat === ScheduleRepeat.Monthly
        ? calendar.monthDay === CronLastDay
          ? 'Last day of each month'
          : `Day ${calendar.monthDay} of each month`
        : 'Daily';
  return `${repeat} at ${calendar.time} (${schedule.timeZone})`;
}

export function scheduleWords(schedule?: ScheduleModel) {
  if (!schedule || schedule.modeType === ScheduleModeType.Manual) return 'On demand';
  const longest =
    schedule.modeType === ScheduleModeType.Adaptive && schedule.maxEvery
      ? ` to ${intervalWords(schedule.maxEvery)}`
      : '';
  const cadence =
    schedule.modeType === ScheduleModeType.Cron
      ? calendarWords(schedule)
      : `Every ${intervalWords(schedule.every)}${longest}`;
  return [cadence, schedule.stage?.startsOn ? `From ${schedule.stage.startsOn}` : '', schedule.isEnabled ? '' : 'Off']
    .filter(Boolean)
    .join(' · ');
}

export function isAutomaticSchedule(schedule: ScheduleModel) {
  return schedule.isEnabled && schedule.modeType !== ScheduleModeType.Manual && schedule.stage?.isDisabled !== true;
}

/** What a turned-off pipeline says: the count it took, and the run that reached it with when. */
export function autoOffWords(autoOff: PipelineAutoOffModel) {
  return {
    words: `Turned off after ${plural(autoOff.failures, 'failed run')}`,
    detail: `Last run ended${autoOff.reasonType ? ` ${outcomeWords(autoOff.reasonType)}` : ''} · ${clockOf(autoOff.atUtc)}`,
  };
}

export function postBatchLimit(
  kind: typeof PipelineStageKind.PostFollowUpCapture | typeof PipelineStageKind.PostContentProcessing,
  model?: string,
) {
  if (kind === PipelineStageKind.PostFollowUpCapture) return PostFollowUpCaptureBatchLimit;
  return model?.trim() ? ModelBatchLimit : DefaultBatchLimit;
}

/** The shortest interval a schedule of a kind may run at, in seconds: 15 for Post FollowUp Capture, else 300. */
export function minimumInterval(kind: ScheduleModel['type']) {
  return kind === PipelineStageKind.PostFollowUpCapture ? PostFollowUpCaptureMinimumInterval : MinimumInterval;
}

/** The longest request gap a stage may set, in ms. */
export const MaxGapMs = MillisecondsPerMinute;
/** The most parallel fetches a Post FollowUp Capture stage may run. */
export const MaxParallel = 16;

/** How a Post Preview Capture stage walks its catalog, in words. */
export function walkWords(walk?: DiscoveryWalkType) {
  if (walk === DiscoveryWalkType.Full) return 'Whole catalog each run';
  if (walk === DiscoveryWalkType.New) return 'Newest pages until a known page';
  return 'Resumes its cursor';
}

/** The gap between a stage's requests, in words: its own, or the host's pace. */
export function gapWords(gapMs?: number) {
  return gapMs === undefined ? 'Host pace' : `${gapMs} ms apart`;
}

/** The parallel fetches of a Post FollowUp Capture stage, in words. */
export function parallelWords(parallel: number) {
  return `${parallel} at once`;
}

export function nextAutomaticSchedule(schedules: readonly ScheduleModel[]) {
  return schedules
    .filter((schedule) => isAutomaticSchedule(schedule) && schedule.nextDueAtUtc)
    .sort((a, b) => Date.parse(a.nextDueAtUtc!) - Date.parse(b.nextDueAtUtc!))[0];
}
