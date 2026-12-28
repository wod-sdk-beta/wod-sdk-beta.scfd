import { differenceInDays, differenceInMonths } from '@wod-sdk-beta/fe/foundation/datetime';
import { instantOf, isDayOnly } from '../datetime/IsoInstant';
import { HoursPerDay, MillisecondsPerMinute, MinutesPerHour, MonthsPerYear } from '../datetime/TimeUnits';
import { wallClockIn } from '../datetime/WallClock';
import { formatSpan, type SpanWords } from './Span';

/** The words an age is written with, each unit with its count. */
export interface AgeWords {
  readonly justNow: string;
  readonly today: string;
  readonly minutes: (count: number) => string;
  readonly hours: (count: number) => string;
  readonly days: (count: number) => string;
  readonly months: (count: number) => string;
  readonly years: (count: number) => string;
  /** An age as a time past: `5 min` gives `5 min ago`. */
  readonly ago: (age: string) => string;
}

/** The words of an age in span units. */
export interface ShortAgeWords extends SpanWords {
  readonly justNow: string;
}

/** The age's words, and whether they name a moment (`just now`, `today`) rather than a length. @internal */
function readAge(value: string | undefined, now: Date, timeZone: string, words: AgeWords) {
  const date = instantOf(value, timeZone);
  if (!date) return undefined;
  const length = (age: string) => ({ age, isMoment: false });
  const moment = (age: string) => ({ age, isMoment: true });
  const from = wallClockIn(date, timeZone);
  const to = wallClockIn(now, timeZone);
  const minutes = Math.floor((now.getTime() - date.getTime()) / MillisecondsPerMinute);
  const hours = Math.floor(minutes / MinutesPerHour);
  // A day alone has no time to count hours or minutes from.
  const days = isDayOnly(value) ? Math.max(0, differenceInDays(from, to)) : Math.floor(hours / HoursPerDay);
  if (days < 1) {
    if (isDayOnly(value)) return moment(words.today);
    if (minutes < 1) return moment(words.justNow);
    return length(minutes < MinutesPerHour ? words.minutes(minutes) : words.hours(hours));
  }
  const months = differenceInMonths(from, to);
  if (months >= MonthsPerYear) return length(words.years(Math.floor(months / MonthsPerYear)));
  return length(months > 0 ? words.months(months) : words.days(days));
}

/** How long ago, from completed minutes to calendar years; a time still ahead reads as this moment. */
export function formatAge(value: string | undefined, now: Date, timeZone: string, words: AgeWords) {
  return readAge(value, now, timeZone, words)?.age;
}

/** The same age as a time past, `3 days ago`; `just now` and `today` stand alone. */
export function formatAgo(value: string | undefined, now: Date, timeZone: string, words: AgeWords) {
  const read = readAge(value, now, timeZone, words);
  if (!read) return undefined;
  return read.isMoment ? read.age : words.ago(read.age);
}

/** How long ago in one span unit, `5 min`, `3 h`, `45 d`; under a minute reads as this moment. */
export function formatShortAge(value: string | undefined, now: Date, timeZone: string, words: ShortAgeWords) {
  const date = instantOf(value, timeZone);
  if (!date) return undefined;
  const minutes = Math.floor((now.getTime() - date.getTime()) / MillisecondsPerMinute);
  return minutes < 1 ? words.justNow : formatSpan(minutes, words, false);
}
