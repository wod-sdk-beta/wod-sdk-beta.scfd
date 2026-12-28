/** The console's English words for times, dates, ages and spans, written on the viewer's own clocks. */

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
  type DayWords,
} from '../../to-extract/foundation/i18n/DateFormatters';
import { consoleNow } from './ConsoleClock';
import { plural } from './ContentSourceWords';

/** The no-value placeholder a word reads as when a date or span is missing. @internal */
const NoValue = '—';

/** The language the console writes its dates in. @internal */
const Locale = 'en-GB';

/** The viewer's time zone, whose clocks every time is written on. @internal */
const ViewerTimeZone = Intl.DateTimeFormat().resolvedOptions().timeZone;

/** The words that name a near day. @internal */
const Days: DayWords = { today: 'today', yesterday: 'yesterday' };

/** The compact words of a span and of an age in span units. @internal */
const Spans: ElapsedWords & ShortAgeWords = {
  justNow: 'just now',
  seconds: (count) => `${count} s`,
  minutes: (count) => `${count} min`,
  hours: (count) => `${count} h`,
  days: (count) => `${count} d`,
};

/** The words of an age. @internal */
const Ages: AgeWords = {
  justNow: Spans.justNow,
  today: Days.today,
  minutes: Spans.minutes,
  hours: (count) => plural(count, 'hour'),
  days: (count) => plural(count, 'day'),
  months: (count) => plural(count, 'month'),
  years: (count) => plural(count, 'year'),
  ago: (age) => `${age} ago`,
};

/** The same words with the hours cut short, as a date pill shows them. @internal */
const CompactAges: AgeWords = { ...Ages, hours: Spans.hours };

/** The symbols a measured duration is written with: a run's length and a model call's latency. */
export const DurationSymbols: DurationWords = {
  milliseconds: (count) => `${count}ms`,
  seconds: (count) => `${count}s`,
  minutes: (count) => `${count}m`,
  hours: (count) => `${count}h`,
};

/** The instant a value names to this viewer, or nothing; a day alone starts at their midnight. */
export function viewerInstant(value?: string) {
  return instantOf(value, ViewerTimeZone);
}

/** A time of day for today (`13:12`), else the day and time (`9 Nov 13:12`). */
export function clockOf(value?: string, now = consoleNow()) {
  return formatClock(value, now, ViewerTimeZone, Locale) ?? NoValue;
}

/** When something happened, in words: `today 13:12`, `yesterday 05:20`, `9 Nov 13:12`. */
export function whenOf(value?: string, now = consoleNow()) {
  return formatWhen(value, now, ViewerTimeZone, Locale, Days) ?? NoValue;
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
  return formatAge(value, now, ViewerTimeZone, compact ? CompactAges : Ages) ?? NoValue;
}

/** The same count with `ago`: `5 min ago`, `3 hours ago`, `1 year ago`; `just now` and `today` stay as they are. */
export function agoOf(value?: string, now = consoleNow()) {
  return formatAgo(value, now, ViewerTimeZone, Ages) ?? NoValue;
}

/** When SCFD last updated its stored copy of a post, only when that came more than a minute after it first took it. */
export function updatedAtOf(firstSeenAt?: string, lastUpdatedAt?: string) {
  const first = viewerInstant(firstSeenAt);
  const last = viewerInstant(lastUpdatedAt);
  return first && last && last.getTime() - first.getTime() > 60_000 ? lastUpdatedAt : undefined;
}

/** An event's dates as the card writes them: `21 Nov`, `21–23 Nov`, `28 Nov – 2 Dec`; a year only when not current. */
export function eventDatesOf(startsAt?: string, endsAt?: string, now = consoleNow()) {
  return formatDateRange(startsAt, endsAt, now, ViewerTimeZone, Locale);
}

/** A calendar date: `21 Nov 2026`. */
export function dateOf(value?: string) {
  return formatDate(value, ViewerTimeZone, Locale) ?? NoValue;
}

/** A date with its time: `21 Nov 2026, 17:00`; a date-only value keeps the date alone. */
export function dateTimeOf(value?: string) {
  return formatDateTime(value, ViewerTimeZone, Locale) ?? NoValue;
}

/** The date a day of a 14-day trend stands for, oldest first, the last one today. */
export function trendDayOf(index: number, length: number, now = consoleNow()) {
  const date = new Date(now);
  date.setUTCDate(now.getUTCDate() - (length - 1 - index));
  return date;
}

/** A UTC calendar day (`2026-11-28`) as the trend reads it, `28 Nov`, or with its year, `28 Nov 2026`. */
export function utcDayOf(day: string, withYear = false) {
  return formatCalendarDay(day, Locale, withYear) ?? day;
}

/** How long ago something was, compact: `just now`, `5 min`, `3 h`, `2 d`. */
export function shortAgeOf(value?: string, now = consoleNow()) {
  return formatShortAge(value, now, ViewerTimeZone, Spans) ?? NoValue;
}

/** How long a run took: `took 40 s`, `took 4 min`, `took 1 h 5 min`; nothing until both times are known. */
export function tookWords(startedAt?: string, finishedAt?: string) {
  const length = formatElapsed(startedAt, finishedAt, ViewerTimeZone, Spans);
  return length === undefined ? undefined : `took ${length}`;
}

/** How long until something is due, rounded up to the next minute: `in 5 min`, `in 2 h 10 min`, `in 3 d`. */
export function dueInWords(value?: string, now = consoleNow()) {
  const date = viewerInstant(value);
  if (!date) return undefined;
  const minutes = Math.max(1, Math.ceil((date.getTime() - now.getTime()) / MillisecondsPerMinute));
  return `in ${formatSpan(minutes, Spans, true)}`;
}

/** An attention row's age: `3 h` ago, or `for 1 h 40 min` while a pause lasts; nothing without a time. */
export function attentionAgeOf(value?: string, now = consoleNow()) {
  const date = viewerInstant(value);
  if (!date) return undefined;
  return date.getTime() > now.getTime() ? `for ${dueInWords(value, now)!.slice(3)}` : shortAgeOf(value, now);
}
