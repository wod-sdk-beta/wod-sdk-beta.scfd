/** Defines how far the activity grid has been read. */
export const ActivityState = {
  /** Refers to the loading state. */
  Loading: 'loading',
  /** Refers to the ready state. */
  Ready: 'ready',
  /** Refers to the failed state. */
  Failed: 'failed',
  /** Refers to the unavailable state. */
  Unavailable: 'unavailable',
} as const;

export type ActivityState = (typeof ActivityState)[keyof typeof ActivityState];
