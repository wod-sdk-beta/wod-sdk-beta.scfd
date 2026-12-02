/** Defines the figures of an activity day besides a stage's run count. */
export const ActivityFigureKey = {
  /** Refers to the failed runs. */
  Failed: 'failed',
  /** Refers to the new posts. */
  New: 'new',
} as const;

export type ActivityFigureKey = (typeof ActivityFigureKey)[keyof typeof ActivityFigureKey];
