/** Defines where one operation of a run stands. */
export const OperationState = {
  /** Refers to the planned state. */
  Planned: 'planned',
  /** Refers to the pending state. */
  Pending: 'pending',
  /** Refers to the running state. */
  Running: 'running',
  /** Refers to the completed state. */
  Completed: 'completed',
  /** Refers to the failed state. */
  Failed: 'failed',
  /** Refers to the skipped state. */
  Skipped: 'skipped',
  /** Refers to the interrupted state. */
  Interrupted: 'interrupted',
} as const;

export type OperationState = (typeof OperationState)[keyof typeof OperationState];
