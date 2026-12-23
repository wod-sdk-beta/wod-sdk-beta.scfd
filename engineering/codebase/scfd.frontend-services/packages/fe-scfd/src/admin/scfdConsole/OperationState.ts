import { OperationResultStatus } from '../../contracts';

/** Defines where one operation of a run stands. */
export const OperationState = {
  /** Refers to the planned state. */
  Planned: 'planned',
  /** Refers to the pending state. */
  Pending: 'pending',
  /** Refers to the running state. */
  Running: 'running',
  ...OperationResultStatus,
} as const;

export type OperationState = (typeof OperationState)[keyof typeof OperationState];
