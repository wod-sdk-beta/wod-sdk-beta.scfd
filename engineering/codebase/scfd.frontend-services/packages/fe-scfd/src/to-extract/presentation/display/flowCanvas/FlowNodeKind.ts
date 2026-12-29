/** Defines what a node of a flow stands for; each kind has its own shape. */
export const FlowNodeKind = {
  /** Refers to a piece of work. */
  Step: 'step',
  /** Refers to what starts a lane. */
  Trigger: 'trigger',
  /** Refers to what waits between two lanes. */
  Store: 'store',
} as const;

export type FlowNodeKind = (typeof FlowNodeKind)[keyof typeof FlowNodeKind];
