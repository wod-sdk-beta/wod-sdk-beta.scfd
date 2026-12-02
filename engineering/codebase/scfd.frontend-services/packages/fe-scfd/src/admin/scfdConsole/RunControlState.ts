/** Defines the run control state. */
export const RunControlState = {
  /** Refers to the due state. */
  Due: 'due',
  /** Refers to the scheduled state. */
  Scheduled: 'scheduled',
  /** Refers to the starting state. */
  Starting: 'starting',
  /** Refers to the failed state. */
  Failed: 'failed',
  /** Refers to the running state. */
  Running: 'running',
  /** Refers to the stopping state. */
  Stopping: 'stopping',
  /** Refers to the disabled state. */
  Disabled: 'disabled',
} as const;

export type RunControlState = (typeof RunControlState)[keyof typeof RunControlState];
