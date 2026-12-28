import { isSameDay, isSameYear, subDays } from '@wod-sdk-beta/fe/foundation/datetime';
import { createLocaleFormatters, monthName } from '@wod-sdk-beta/fe/foundation/i18n';
import { instantOf } from '../datetime/IsoInstant';
import { MaxDayOfMonth, MonthsPerYear } from '../datetime/TimeUnits';
import { wallClockIn } from '../datetime/WallClock';

/** The year, month and optional day a stated value starts with. @internal */
const CalendarDateRegex = /^(\d{4})-(\d{2})(?:-(\d{2}))?/;

/** A value that carries a time of day: `T09:30`. @internal */
const TimeOfDayRegex = /T\d{2}:\d{2}/;

/** The fields of a time of day, `13:12`. @internal */
const Time: Intl.DateTimeFormatOptions = { hour: '2-digit', minute: '2-digit', hourCycle: 'h23' };

/** The fields of a day within a year, `9 Nov`. @internal */
const DayMonth: Intl.DateTimeFormatOptions = { day: 'numeric', month: 'short' };

/** The fields of a whole date, `9 Nov 2026`. @internal */
const FullDate: Intl.DateTimeFormatOptions = { day: 'numeric', month: 'short', year: 'numeric' };

/** The words that name a day by how near it is. */
export interface DayWords {
  readonly today: string;
  readonly yesterday: string;
}

/** An instant written by the fields asked for, on `timeZone`'s clocks. @internal */
function write(date: Date, fields: Intl.DateTimeFormatOptions, timeZone: string, locale: string) {
  return createLocaleFormatters(locale).date(date, { ...fields, timeZone });
}

/** A time of day for today (`13:12`), else the day and time (`9 Nov 13:12`); nothing for an unreadable value. */
export function formatClock(value: string | undefined, now: Date, timeZone: string, locale: string) {
  const date = instantOf(value, timeZone);
  if (!date) return undefined;
  const time = write(date, Time, timeZone, locale);
  return isSameDay(wallClockIn(date, timeZone), wallClockIn(now, timeZone))
    ? time
    : `${write(date, DayMonth, timeZone, locale)} ${time}`;
}

/** When something happened: `today 13:12`, `yesterday 05:20`, `9 Nov 13:12`, with the year when it is another. */
export function formatWhen(value: string | undefined, now: Date, timeZone: string, locale: string, words: DayWords) {
  const date = instantOf(value, timeZone);
  if (!date) return undefined;
  const time = write(date, Time, timeZone, locale);
  const day = wallClockIn(date, timeZone);
  const today = wallClockIn(now, timeZone);
  if (isSameDay(day, today)) return `${words.today} ${time}`;
  if (isSameDay(day, subDays(today, 1))) return `${words.yesterday} ${time}`;
  return `${write(date, isSameYear(day, today) ? DayMonth : FullDate, timeZone, locale)} ${time}`;
}

/** A date: `21 Nov 2026`; nothing for an unreadable value. */
export function formatDate(value: string | undefined, timeZone: string, locale: string) {
  const date = instantOf(value, timeZone);
  return date ? write(date, FullDate, timeZone, locale) : undefined;
}

/** A date with its time, `21 Nov 2026, 17:00`; a value that states no time keeps the date alone. */
export function formatDateTime(value: string | undefined, timeZone: string, locale: string) {
  const date = instantOf(value, timeZone);
  if (!date) return undefined;
  const day = write(date, FullDate, timeZone, locale);
  return TimeOfDayRegex.test(value ?? '') ? `${day}, ${write(date, Time, timeZone, locale)}` : day;
}

/** A calendar day (`2026-11-28`) that no time zone moves: `28 Nov`, or `28 Nov 2026` with its year. */
export function formatCalendarDay(day: string, locale: string, isYearShown: boolean) {
  const date = instantOf(`${day}T00:00:00Z`, 'UTC');
  return date ? write(date, isYearShown ? FullDate : DayMonth, 'UTC', locale) : undefined;
}

/** The year, month and day a stated value names, read from its own text so no time zone moves it. @internal */
function calendarPartsOf(value?: string) {
  const match = CalendarDateRegex.exec(value ?? '');
  if (!match) return undefined;
  const year = Number(match[1]);
  const month = Number(match[2]);
  const day = match[3] ? Number(match[3]) : undefined;
  if (month < 1 || month > MonthsPerYear || (day !== undefined && (day < 1 || day > MaxDayOfMonth))) return undefined;
  return { year, month, ...(day === undefined ? {} : { day }) };
}

/** A stated date's fields. @internal */
type CalendarParts = NonNullable<ReturnType<typeof calendarPartsOf>>;

/** A number that orders stated dates. @internal */
const orderOf = (parts: CalendarParts) => (parts.year * MonthsPerYear + parts.month) * 32 + (parts.day ?? 0);

/** Stated dates, day before month, `21 Nov`, `21–23 Nov`, `28 Nov – 2 Dec`: a year only when it is not `now`'s. */
export function formatDateRange(
  startsAt: string | undefined,
  endsAt: string | undefined,
  now: Date,
  timeZone: string,
  locale: string,
) {
  const start = calendarPartsOf(startsAt);
  if (!start) return undefined;
  const thisYear = wallClockIn(now, timeZone).getFullYear();
  const withYear = (text: string, year: number) => (year === thisYear ? text : `${text} ${year}`);
  const month = (parts: CalendarParts) => monthName(parts.month, locale, 'short');
  const dayText = (parts: CalendarParts) => (parts.day === undefined ? month(parts) : `${parts.day} ${month(parts)}`);
  const end = calendarPartsOf(endsAt);
  if (start.day === undefined || !end || end.day === undefined || orderOf(end) <= orderOf(start))
    return withYear(dayText(start), start.year);
  if (end.year === start.year && end.month === start.month)
    return withYear(`${start.day}–${end.day} ${month(start)}`, start.year);
  if (end.year === start.year) return withYear(`${dayText(start)} – ${dayText(end)}`, start.year);
  const overYear = orderOf({ ...end, year: start.year }) < orderOf(start);
  if (overYear && end.year === start.year + 1) return withYear(`${dayText(start)} – ${dayText(end)}`, end.year);
  return `${dayText(start)} ${start.year} – ${dayText(end)} ${end.year}`;
}
