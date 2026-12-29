import {
  type PipelineAutoOffModel,
  type RunTriggerType,
  type ScheduleModel,
  DiscoveryWalkType,
  ScheduleModeType,
} from '../../contracts';
import { capitalize } from '@wod-sdk-beta/fe/foundation/formatters';
import { weekdayName } from '@wod-sdk-beta/fe/foundation/i18n';
import { formatMeasuredDuration } from '../../to-extract/foundation/formatters/Duration';
import { consoleLocale, consoleTable, consoleTexts } from './ConsoleLanguage';
import { clockOf, DurationSymbols } from './DateWords';
import { outcomeWords } from './RunWords';
import { ScheduleRepeat } from './ScheduleRepeat';
import {
  DaysPerWeek,
  MinutesPerDay,
  MinutesPerHour,
  SecondsPerMinute,
  TimeFieldWidth,
} from '../../to-extract/foundation/datetime/TimeUnits';
import { isoWeekdayOf, Weekday, WeekFromMonday } from '../../to-extract/foundation/datetime/Weekday';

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

/** What queued a run, in words. */
export const TriggerWords: Record<RunTriggerType, string> = consoleTable((texts) => texts.schedules.triggers);

/** How long something took, from start to end: `850ms`, `12.3s`, `4m 12s`; nothing until both ends are known. */
export function durationWords(startedAtUtc?: string, finishedAtUtc?: string) {
  if (!startedAtUtc || !finishedAtUtc) return undefined;
  const ms = Date.parse(finishedAtUtc) - Date.parse(startedAtUtc);
  return Number.isFinite(ms) ? formatMeasuredDuration(ms, DurationSymbols) : undefined;
}

/** A day of the week in the language on the screen, short or in full. @internal */
function weekdayWords(day: Weekday, width: 'short' | 'long') {
  return weekdayName(isoWeekdayOf(day), consoleLocale(), width);
}

/** The days of the week from Monday, each with its short and its full name. */
export function weekdayChoices() {
  return WeekFromMonday.map((value) => ({
    value,
    label: capitalize(weekdayWords(value, 'short')),
    name: capitalize(weekdayWords(value, 'long')),
  }));
}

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
      ? WeekFromMonday.filter((day) => calendar.weekdays.includes(day)).join(',')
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
  const words = consoleTexts().schedules.interval;
  const minutes = intervalMinutes(value);
  if (!minutes) return value ?? words.hours(1);
  if (minutes < 1) return words.seconds(Math.round(minutes * SecondsPerMinute));
  if (minutes % MinutesPerDay === 0) return words.days(minutes / MinutesPerDay);
  if (minutes % MinutesPerHour === 0) return words.hours(minutes / MinutesPerHour);
  return words.minutes(Number(minutes.toFixed(2)));
}

function calendarWords({ cron, timeZone }: ScheduleModel) {
  const words = consoleTexts().schedules.line;
  const calendar = readCalendar(cron);
  if (!calendar) return words.custom(timeZone);
  const { repeat, time, weekdays, monthDay } = calendar;
  if (repeat === ScheduleRepeat.Weekly) {
    const days = WeekFromMonday.filter((day) => weekdays.includes(day)).map((day) => weekdayWords(day, 'short'));
    return words.weekly(capitalize(days.join(', ')), time, timeZone);
  }
  if (repeat === ScheduleRepeat.Monthly)
    return monthDay === CronLastDay ? words.monthEnd(time, timeZone) : words.monthly(monthDay, time, timeZone);
  return words.daily(time, timeZone);
}

/** A repeating schedule's interval, or the range an adaptive one moves in. @internal */
function everyWords({ modeType, every, maxEvery }: ScheduleModel) {
  const words = consoleTexts().schedules.line;
  return modeType === ScheduleModeType.Adaptive && maxEvery
    ? words.everyRange(intervalWords(every), intervalWords(maxEvery))
    : words.every(intervalWords(every));
}

export function scheduleWords(schedule?: ScheduleModel) {
  const words = consoleTexts().schedules.line;
  if (!schedule || schedule.modeType === ScheduleModeType.Manual) return words.onDemand;
  const cadence = schedule.modeType === ScheduleModeType.Cron ? calendarWords(schedule) : everyWords(schedule);
  const startsOn = schedule.stage?.startsOn;
  return [cadence, startsOn ? words.from(startsOn) : '', schedule.isEnabled ? '' : words.off]
    .filter(Boolean)
    .join(' · ');
}

export function isAutomaticSchedule(schedule: ScheduleModel) {
  return schedule.isEnabled && schedule.modeType !== ScheduleModeType.Manual && schedule.stage?.isDisabled !== true;
}

/** What a turned-off pipeline says: the count it took, and the run that reached it with when. */
export function autoOffWords(autoOff: PipelineAutoOffModel) {
  const words = consoleTexts().schedules.autoOff;
  const ended = autoOff.reasonType ? words.endedWith(outcomeWords(autoOff.reasonType)) : words.ended;
  return { words: words.turnedOff(autoOff.failures), detail: `${ended} · ${clockOf(autoOff.atUtc)}` };
}

/** How a Post Preview Capture stage walks its catalog, in words. */
export function walkWords(walk?: DiscoveryWalkType) {
  const words = consoleTexts().schedules.walks;
  if (walk === DiscoveryWalkType.Full) return words.full;
  if (walk === DiscoveryWalkType.New) return words.new;
  return words.resume;
}

/** The gap between a stage's requests, in words: its own, or the host's pace. */
export function gapWords(gapMs?: number) {
  const words = consoleTexts().schedules;
  return gapMs === undefined ? words.hostPace : words.apart(gapMs);
}

/** The parallel fetches of a Post FollowUp Capture stage, in words. */
export function parallelWords(parallel: number) {
  return consoleTexts().schedules.atOnce(parallel);
}

export function nextAutomaticSchedule(schedules: readonly ScheduleModel[]) {
  return schedules
    .filter((schedule) => isAutomaticSchedule(schedule) && schedule.nextDueAtUtc)
    .sort((a, b) => Date.parse(a.nextDueAtUtc!) - Date.parse(b.nextDueAtUtc!))[0];
}
