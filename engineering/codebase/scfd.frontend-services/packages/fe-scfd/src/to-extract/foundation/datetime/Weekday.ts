import { DaysPerWeek } from './TimeUnits';

/** Defines the weekdays by their cron and calendar number: Sunday is 0. */
export const Weekday = {
  /** Refers to Sunday. */
  Sunday: 0,
  /** Refers to Monday. */
  Monday: 1,
  /** Refers to Tuesday. */
  Tuesday: 2,
  /** Refers to Wednesday. */
  Wednesday: 3,
  /** Refers to Thursday. */
  Thursday: 4,
  /** Refers to Friday. */
  Friday: 5,
  /** Refers to Saturday. */
  Saturday: 6,
} as const;

export type Weekday = (typeof Weekday)[keyof typeof Weekday];

/** The week's days Monday first, the order ISO 8601 counts them in. */
export const WeekFromMonday: readonly Weekday[] = [
  Weekday.Monday,
  Weekday.Tuesday,
  Weekday.Wednesday,
  Weekday.Thursday,
  Weekday.Friday,
  Weekday.Saturday,
  Weekday.Sunday,
];

/** A weekday's ISO 8601 number, Monday 1 to Sunday 7: the number the SDK's `weekdayName` takes. */
export function isoWeekdayOf(day: Weekday) {
  return day === Weekday.Sunday ? DaysPerWeek : day;
}
