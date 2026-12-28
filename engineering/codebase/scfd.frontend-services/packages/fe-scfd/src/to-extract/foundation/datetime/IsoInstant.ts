import { instantAt } from './WallClock';

/** A day with no time: `2026-11-21`. @internal */
const DayOnlyRegex = /^\d{4}-\d{2}-\d{2}$/;

/** A day and a time with no offset: `2026-11-21T09:30`. @internal */
const OffsetlessRegex = /^\d{4}-\d{2}-\d{2}[T ]\d{2}:\d{2}(:\d{2}(\.\d+)?)?$/;

/** Whether a value names a day and no time: `2026-11-21`. */
export function isDayOnly(value?: string) {
  return DayOnlyRegex.test(value ?? '');
}

/** The instant a value names, or nothing; a day alone or a time with no offset is read on `timeZone`'s clocks. */
export function instantOf(value: string | undefined, timeZone: string): Date | undefined {
  if (!value) return undefined;
  const isReading = isDayOnly(value) || OffsetlessRegex.test(value);
  const text = isDayOnly(value) ? `${value}T00:00:00` : value.replace(' ', 'T');
  const date = new Date(isReading ? `${text}Z` : value);
  if (Number.isNaN(date.getTime())) return undefined;
  return isReading ? instantAt(date, timeZone) : date;
}
