import {
  MillisecondsPerMinute,
  MinutesPerDay,
  MinutesPerHour,
  MinutesPerWeek,
  SecondsPerMinute,
} from '../../to-extract/foundation/datetime/TimeUnits';
import { formatSpan, type SpanWords } from '../../to-extract/foundation/formatters/Span';
import { CheckChoice } from './CheckChoice';
import { DatesTexts } from './texts/dates/DatesTexts';
import { SchedulesTexts } from './texts/schedules/SchedulesTexts';
import { ContentSourceControlLabels } from './ContentSourceWords';
import { attentionAgeOf, viewerInstant } from './DateWords';

/** An ISO-8601 duration with week, day, hour, minute and second parts. @internal */
const IsoDurationRegex =
  /^P(?:(\d+(?:\.\d+)?)W)?(?:(\d+(?:\.\d+)?)D)?(?:T(?:(\d+(?:\.\d+)?)H)?(?:(\d+(?:\.\d+)?)M)?(?:(\d+(?:\.\d+)?)S)?)?$/;

/** The ISO-8601 durations that name no time at all. @internal */
const EmptyDurations: readonly string[] = ['P', 'PT'];

/** The pace is rounded to a tenth of a second: this many milliseconds (ms). @internal */
const PaceStepMs = 100;

/** Tenths of a second in one second. @internal */
const PaceStepsPerSecond = 10;

/** The span words of a next collection: its units in words, or cut short where the room is. @internal */
const nextSpans = (isCompact: boolean): SpanWords => {
  const { minutes, hours, days } = SchedulesTexts.next;
  return { days, ...(isCompact ? DatesTexts.short : { minutes, hours }) };
};

/** A collection's next time, rounded up to the minute, hour or day; once passed, `due`, then `due · 4 min late`. */
export function nextPostFollowUpCaptureWords(value?: string, now = new Date(), compact = false) {
  const words = SchedulesTexts.next;
  const due = viewerInstant(value);
  if (!due) return compact ? ContentSourceControlLabels.NotScheduled : words.notScheduled;
  const remaining = due.getTime() - now.getTime();
  if (remaining <= 0) {
    if (!compact) return words.due;
    // Late by a minute or more: `due · 4 min late`, in the attention rows' age words.
    return -remaining < 60_000
      ? ContentSourceControlLabels.Due
      : `${ContentSourceControlLabels.Due} · ${words.late(attentionAgeOf(value, now)!)}`;
  }
  const span = formatSpan(Math.ceil(remaining / MillisecondsPerMinute), nextSpans(compact), true);
  return compact ? span : words.in(span);
}

/** Defines where a next run stands against its time: ahead, passed, or passed by `NextRunLateMs` or more. */
export const NextRunTiming = {
  /** Refers to the scheduled timing. */
  Scheduled: 'scheduled',
  /** Refers to the due timing. */
  Due: 'due',
  /** Refers to the late timing. */
  Late: 'late',
} as const;

export type NextRunTiming = (typeof NextRunTiming)[keyof typeof NextRunTiming];

/** How long past its time a next run waits before it reads `late` (minutes). */
const NextRunLateMinutes = 15;

/** How long past its time a next run waits before it reads `late`: 15 minutes (ms). */
export const NextRunLateMs = NextRunLateMinutes * MillisecondsPerMinute;

/** Where a next run stands: `scheduled` while ahead or unknown, `due` once passed, `late` from 15 minutes past. */
export function nextRunTiming(value?: string, now = new Date()): NextRunTiming {
  const at = viewerInstant(value);
  if (!at) return NextRunTiming.Scheduled;
  const late = now.getTime() - at.getTime();
  if (late < 0) return NextRunTiming.Scheduled;
  return late < NextRunLateMs ? NextRunTiming.Due : NextRunTiming.Late;
}

/** Reads an ISO-8601 duration (`PT6H`, `P1D`, `PT90M`) as minutes; nothing for an unreadable one. */
export function minutesOf(duration?: string) {
  const match = duration?.match(IsoDurationRegex);
  if (!match || (duration !== undefined && EmptyDurations.includes(duration))) return undefined;
  return (
    Number(match[1] ?? 0) * MinutesPerWeek +
    Number(match[2] ?? 0) * MinutesPerDay +
    Number(match[3] ?? 0) * MinutesPerHour +
    Number(match[4] ?? 0) +
    Number(match[5] ?? 0) / SecondsPerMinute
  );
}

/** An interval in words: `every 6 hours`, `every hour`, `daily`, `weekly`, `every 30 minutes`. */
export function intervalWords(duration?: string) {
  const words = SchedulesTexts.cadence;
  const minutes = minutesOf(duration);
  if (minutes === undefined) return words.onDemand;
  if (minutes === MinutesPerWeek) return words.weekly;
  if (minutes === MinutesPerDay) return words.daily;
  if (minutes % MinutesPerDay === 0) return words.days(minutes / MinutesPerDay);
  if (minutes === MinutesPerHour) return words.hourly;
  if (minutes % MinutesPerHour === 0) return words.hours(minutes / MinutesPerHour);
  return words.minutes(Math.round(minutes));
}

/** The check choice a schedule matches: off, daily or weekly. */
export function checkChoiceOf(checkEvery?: string): CheckChoice {
  const minutes = minutesOf(checkEvery);
  if (minutes === undefined) return CheckChoice.Off;
  return minutes >= MinutesPerWeek ? CheckChoice.Weekly : CheckChoice.Daily;
}

/** The hours a capture schedule runs every, rounded to a whole hour. */
export function hoursOf(captureEvery?: string) {
  const minutes = minutesOf(captureEvery);
  return minutes === undefined ? undefined : Math.max(1, Math.round(minutes / MinutesPerHour));
}

/** How politely a source is read: `a page every 5 s`. */
export function paceWords(minDelayMs: number) {
  const seconds = Math.round(minDelayMs / PaceStepMs) / PaceStepsPerSecond;
  return SchedulesTexts.pace(seconds);
}
