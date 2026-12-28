import { MillisecondsPerMinute, MillisecondsPerSecond, SecondsPerHour, SecondsPerMinute } from '../datetime/TimeUnits';

/** The words a measured duration's units are written with, each with its count. */
export interface DurationWords {
  readonly milliseconds: (count: number) => string;
  /** Takes whole seconds, or seconds already written to one decimal (`1.8`). */
  readonly seconds: (count: number | string) => string;
  readonly minutes: (count: number) => string;
  readonly hours: (count: number) => string;
}

/** A latency in milliseconds under a second, else in seconds to one decimal: `850ms`, `1.8s`. */
export function formatLatency(milliseconds: number, words: DurationWords) {
  return milliseconds < MillisecondsPerSecond
    ? words.milliseconds(Math.round(milliseconds))
    : words.seconds((milliseconds / MillisecondsPerSecond).toFixed(1));
}

/** A measured duration: a latency under a minute, else two units with zeroes kept, `4m 0s`, `1h 0m`. */
export function formatMeasuredDuration(milliseconds: number, words: DurationWords) {
  if (milliseconds < MillisecondsPerMinute) return formatLatency(Math.max(0, milliseconds), words);
  const seconds = Math.round(milliseconds / MillisecondsPerSecond);
  const hours = Math.floor(seconds / SecondsPerHour);
  const minutes = Math.floor((seconds % SecondsPerHour) / SecondsPerMinute);
  return hours
    ? `${words.hours(hours)} ${words.minutes(minutes)}`
    : `${words.minutes(minutes)} ${words.seconds(seconds % SecondsPerMinute)}`;
}
