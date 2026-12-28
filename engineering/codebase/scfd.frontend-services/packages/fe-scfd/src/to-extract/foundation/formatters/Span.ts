import { instantOf } from '../datetime/IsoInstant';
import { MillisecondsPerSecond, MinutesPerDay, MinutesPerHour, SecondsPerMinute } from '../datetime/TimeUnits';

/** The words a span's units are written with, each with its count. */
export interface SpanWords {
  readonly minutes: (count: number) => string;
  readonly hours: (count: number) => string;
  readonly days: (count: number) => string;
}

/** The span words of a length that can be shorter than a minute. */
export interface ElapsedWords extends SpanWords {
  readonly seconds: (count: number) => string;
}

/** Minutes in their largest unit, `5 min`, `2 h 10 min`, `3 d`: minutes past an hour show only when asked. */
export function formatSpan(minutes: number, words: SpanWords, isHourRemainderShown: boolean) {
  if (minutes < MinutesPerHour) return words.minutes(minutes);
  if (minutes >= MinutesPerDay) return words.days(Math.floor(minutes / MinutesPerDay));
  const rest = minutes % MinutesPerHour;
  const hours = words.hours(Math.floor(minutes / MinutesPerHour));
  return isHourRemainderShown && rest ? `${hours} ${words.minutes(rest)}` : hours;
}

/** The length from one value to another, seconds under a minute; nothing until both read, `0` when reversed. */
export function formatElapsed(
  startedAt: string | undefined,
  finishedAt: string | undefined,
  timeZone: string,
  words: ElapsedWords,
) {
  const start = instantOf(startedAt, timeZone);
  const end = instantOf(finishedAt, timeZone);
  if (!start || !end) return undefined;
  const seconds = Math.max(0, Math.round((end.getTime() - start.getTime()) / MillisecondsPerSecond));
  return seconds < SecondsPerMinute
    ? words.seconds(seconds)
    : formatSpan(Math.round(seconds / SecondsPerMinute), words, true);
}
