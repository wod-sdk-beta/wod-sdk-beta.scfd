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
