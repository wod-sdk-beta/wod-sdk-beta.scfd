/** Defines the schedule repeat. */
export const ScheduleRepeat = {
  /** Refers to the daily repeat. */
  Daily: 'daily',
  /** Refers to the weekly repeat. */
  Weekly: 'weekly',
  /** Refers to the monthly repeat. */
  Monthly: 'monthly',
} as const;

export type ScheduleRepeat = (typeof ScheduleRepeat)[keyof typeof ScheduleRepeat];
