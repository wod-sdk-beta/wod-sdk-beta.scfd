/** Defines the run phase. */
export const RunPhase = {
  /** Refers to the idle phase. */
  Idle: 'idle',
  /** Refers to the starting phase. */
  Starting: 'starting',
  /** Refers to the failed phase. */
  Failed: 'failed',
  /** Refers to the stopping phase. */
  Stopping: 'stopping',
  /** Refers to the stop failed phase. */
  StopFailed: 'stopFailed',
} as const;

export type RunPhase = (typeof RunPhase)[keyof typeof RunPhase];
