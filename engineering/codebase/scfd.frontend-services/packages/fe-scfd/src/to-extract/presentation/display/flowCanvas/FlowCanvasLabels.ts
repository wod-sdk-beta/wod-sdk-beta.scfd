import { FlowNodeState } from './FlowNodeState';

/** The texts of a flow canvas, for its zoom buttons and for a screen reader. */
export interface FlowCanvasLabels {
  /** The role of the whole area. */
  readonly canvas: string;
  /** How the keyboard moves through the nodes. */
  readonly hint: string;
  readonly states: Readonly<Record<FlowNodeState, string>>;
  readonly controls: string;
  readonly zoomIn: string;
  readonly zoomOut: string;
  readonly reset: string;
  readonly fit: string;
  /** One node of an announced change of state. */
  readonly stateOf: (label: string, state: string) => string;
}

/** The labels a caller leaves out. */
export const DefaultFlowCanvasLabels: FlowCanvasLabels = {
  canvas: 'canvas',
  hint: 'Arrow keys move between the nodes, Enter opens one, Escape closes it.',
  states: {
    [FlowNodeState.Planned]: 'planned',
    [FlowNodeState.Pending]: 'pending',
    [FlowNodeState.Running]: 'running',
    [FlowNodeState.Completed]: 'completed',
    [FlowNodeState.Failed]: 'failed',
    [FlowNodeState.Skipped]: 'skipped',
    [FlowNodeState.Interrupted]: 'interrupted',
  },
  controls: 'Zoom',
  zoomIn: 'Zoom in',
  zoomOut: 'Zoom out',
  reset: 'reset zoom',
  fit: 'Fit to view',
  stateOf: (label, state) => `${label} ${state}`,
};
