/** The console's words for times, dates, ages and spans, written on the viewer's own clocks. */

import { instantOf, isDayOnly } from '../../to-extract/foundation/datetime/IsoInstant';
import { MillisecondsPerDay, MillisecondsPerMinute } from '../../to-extract/foundation/datetime/TimeUnits';
import {
  formatAge,
  formatAgo,
  formatShortAge,
  type AgeWords,
  type ShortAgeWords,
} from '../../to-extract/foundation/formatters/Age';
import type { DurationWords } from '../../to-extract/foundation/formatters/Duration';
import { formatElapsed, formatSpan, type ElapsedWords } from '../../to-extract/foundation/formatters/Span';
import {
  formatCalendarDay,
  formatClock,
  formatDate,
  formatDateRange,
  formatDateTime,
  formatWhen,
} from '../../to-extract/foundation/formatters/DateFormatters';
import { consoleNow } from './ConsoleClock';

import { DatesTexts } from './texts/dates/DatesTexts';

/** The no-value placeholder a word reads as when a date or span is missing. @internal */
const NoValue = '—';

/** The viewer's time zone, whose clocks every time is written on. @internal */
const ViewerTimeZone = Intl.DateTimeFormat().resolvedOptions().timeZone;

/** The compact words of a span and of an age in span units. @internal */
const SpanWordsWithNow: ElapsedWords & ShortAgeWords = { ...DatesTexts.span, justNow: DatesTexts.justNow };

/** The words of an age; the compact ones cut minutes and hours short, as a date pill shows them. @internal */
function ageWords(isCompact: boolean): AgeWords {
  const { span, short, age, justNow, today, ago } = DatesTexts;
  return { ...age, justNow, today, ago, minutes: span.minutes, ...(isCompact && short) };
}

/** The symbols a measured duration is written with: a run's length and a model call's latency. */
export const DurationSymbols: DurationWords = DatesTexts.measured;

/** The instant a value names to this viewer, or nothing; a day alone starts at their midnight. */
export function viewerInstant(value?: string) {
  return instantOf(value, ViewerTimeZone);
}

/** A time of day for today (`13:12`), else the day and time (`9 Nov 13:12`). */
export function clockOf(value?: string, now = consoleNow()) {
  return formatClock(value, now, ViewerTimeZone) ?? NoValue;
}

/** When something happened, in words: `today 13:12`, `yesterday 05:20`, `9 Nov 13:12`. */
export function whenOf(value?: string, now = consoleNow()) {
  return formatWhen(value, now, ViewerTimeZone, DatesTexts) ?? NoValue;
}

/** The instant a stated end covers: a day-only value (`2026-11-21`) runs to that day's end. @internal */
function endInstant(value?: string) {
  const date = viewerInstant(value);
  if (!date || !value) return undefined;
  return isDayOnly(value) ? new Date(date.getTime() + MillisecondsPerDay) : date;
}

/** Whether a post's event is still on: `ongoing` from its start to its end, `finished` after; no end says nothing. */
export function timingOf(startsAt?: string, endsAt?: string, now = consoleNow()): 'ongoing' | 'finished' | undefined {
  const end = endInstant(endsAt);
  if (!end) return undefined;
  if (end.getTime() <= now.getTime()) return 'finished';
  const start = viewerInstant(startsAt);
  return start && start.getTime() <= now.getTime() ? 'ongoing' : undefined;
}

/** Formats elapsed time for an icon-led label, from minutes through calendar months and years. */
export function ageOf(value?: string, now = consoleNow(), compact = false) {
  return formatAge(value, now, ViewerTimeZone, ageWords(compact)) ?? NoValue;
}

/** The same count with `ago`: `5 min ago`, `3 hours ago`, `1 year ago`; `just now` and `today` stay as they are. */
export function agoOf(value?: string, now = consoleNow()) {
  return formatAgo(value, now, ViewerTimeZone, ageWords(false)) ?? NoValue;
}

/** When SCFD last updated its stored copy of a post, only when that came more than a minute after it first took it. */
export function updatedAtOf(firstSeenAt?: string, lastUpdatedAt?: string) {
  const first = viewerInstant(firstSeenAt);
  const last = viewerInstant(lastUpdatedAt);
  return first && last && last.getTime() - first.getTime() > 60_000 ? lastUpdatedAt : undefined;
}

/** An event's dates as the card writes them: `21 Nov`, `21–23 Nov`, `28 Nov – 2 Dec`; a year only when not current. */
export function eventDatesOf(startsAt?: string, endsAt?: string, now = consoleNow()) {
  return formatDateRange(startsAt, endsAt, now, ViewerTimeZone);
}

/** A calendar date: `21 Nov 2026`. */
export function dateOf(value?: string) {
  return formatDate(value, ViewerTimeZone) ?? NoValue;
}

/** A date with its time: `21 Nov 2026, 17:00`; a date-only value keeps the date alone. */
export function dateTimeOf(value?: string) {
  return formatDateTime(value, ViewerTimeZone) ?? NoValue;
}

/** The date a day of a 14-day trend stands for, oldest first, the last one today. */
export function trendDayOf(index: number, length: number, now = consoleNow()) {
  const date = new Date(now);
  date.setUTCDate(now.getUTCDate() - (length - 1 - index));
  return date;
}

/** A UTC calendar day (`2026-11-28`) as the trend reads it, `28 Nov`, or with its year, `28 Nov 2026`. */
export function utcDayOf(day: string, withYear = false) {
  return formatCalendarDay(day, withYear) ?? day;
}

/** How long ago something was, compact: `just now`, `5 min`, `3 h`, `2 d`. */
export function shortAgeOf(value?: string, now = consoleNow()) {
  return formatShortAge(value, now, ViewerTimeZone, { ...SpanWordsWithNow, ...DatesTexts.short }) ?? NoValue;
}

/** How long a run at work has lasted, from its first full minute on: `3 min`, `1 h 5 min`; compact cuts units short. */
export function lastedOf(startedAt: string | undefined, compact: boolean, now = consoleNow()) {
  const start = viewerInstant(startedAt);
  const minutes = start ? Math.floor((now.getTime() - start.getTime()) / MillisecondsPerMinute) : 0;
  const words = { ...SpanWordsWithNow, ...(compact && DatesTexts.short) };
  return minutes > 0 ? formatSpan(minutes, words, true) : undefined;
}

/** How long a run took: `took 40 s`, `took 4 min`, `took 1 h 5 min`; nothing until both times are known. */
export function tookWords(startedAt?: string, finishedAt?: string) {
  const length = formatElapsed(startedAt, finishedAt, ViewerTimeZone, SpanWordsWithNow);
  return length === undefined ? undefined : DatesTexts.took(length);
}

/** The time until a moment, rounded up to the next minute: `5 min`, `2 h 10 min`. @internal */
function spanUntil(date: Date, now: Date) {
  const minutes = Math.max(1, Math.ceil((date.getTime() - now.getTime()) / MillisecondsPerMinute));
  return formatSpan(minutes, SpanWordsWithNow, true);
}

/** How long until something is due, rounded up to the next minute: `in 5 min`, `in 2 h 10 min`, `in 3 d`. */
export function dueInWords(value?: string, now = consoleNow()) {
  const date = viewerInstant(value);
  return date ? DatesTexts.dueIn(spanUntil(date, now)) : undefined;
}

/** An attention row's age: `3 h` ago, or `for 1 h 40 min` while a pause lasts; nothing without a time. */
export function attentionAgeOf(value?: string, now = consoleNow()) {
  const date = viewerInstant(value);
  if (!date) return undefined;
  return date.getTime() > now.getTime() ? DatesTexts.lasts(spanUntil(date, now)) : shortAgeOf(value, now);
}
