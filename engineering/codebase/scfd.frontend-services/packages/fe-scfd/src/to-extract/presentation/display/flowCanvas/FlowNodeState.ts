/** Defines where one node of a flow stands. */
export const FlowNodeState = {
  /** Refers to a node no flow has asked for yet. */
  Planned: 'planned',
  /** Refers to a node a running flow has not reached. */
  Pending: 'pending',
  /** Refers to a node at work. */
  Running: 'running',
  /** Refers to a node that finished well. */
  Completed: 'completed',
  /** Refers to a node that failed. */
  Failed: 'failed',
  /** Refers to a node the flow passed over. */
  Skipped: 'skipped',
  /** Refers to a node stopped before its end. */
  Interrupted: 'interrupted',
} as const;

export type FlowNodeState = (typeof FlowNodeState)[keyof typeof FlowNodeState];
