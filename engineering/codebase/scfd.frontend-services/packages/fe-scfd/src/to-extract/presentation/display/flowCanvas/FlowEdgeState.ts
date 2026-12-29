import { FlowNodeState } from './FlowNodeState';

/** Defines how a connector between two nodes is drawn. */
export const FlowEdgeState = {
  /** Refers to a connector nothing has passed. */
  Waiting: 'waiting',
  /** Refers to a connector into a node at work. */
  Running: 'running',
  /** Refers to a connector that was passed. */
  Done: 'done',
  /** Refers to a connector into a node the flow passed over. */
  Skipped: 'skipped',
  /** Refers to a connector into a failed node. */
  Failed: 'failed',
} as const;

export type FlowEdgeState = (typeof FlowEdgeState)[keyof typeof FlowEdgeState];

/** What the state of the node a connector enters makes of it. @internal */
const EdgeStateInto: Record<FlowNodeState, FlowEdgeState> = {
  [FlowNodeState.Planned]: FlowEdgeState.Waiting,
  [FlowNodeState.Pending]: FlowEdgeState.Waiting,
  [FlowNodeState.Running]: FlowEdgeState.Running,
  [FlowNodeState.Completed]: FlowEdgeState.Done,
  [FlowNodeState.Failed]: FlowEdgeState.Failed,
  [FlowNodeState.Skipped]: FlowEdgeState.Skipped,
  [FlowNodeState.Interrupted]: FlowEdgeState.Done,
};

/** The usual state of a connector between two nodes; a target without a state follows its source. */
export function flowEdgeStateOf(from?: FlowNodeState, to?: FlowNodeState): FlowEdgeState {
  if (to) return EdgeStateInto[to];
  if (from === FlowNodeState.Skipped) return FlowEdgeState.Skipped;
  return from === FlowNodeState.Completed ? FlowEdgeState.Done : FlowEdgeState.Waiting;
}
