/** Defines the views of one pipeline or stage. */
export const PipelineTab = {
  /** Refers to the canvas tab. */
  Canvas: 'canvas',
  /** Refers to the overview tab. */
  Overview: 'overview',
  /** Refers to the logs tab. */
  Logs: 'logs',
  /** Refers to the discoveries tab. */
  Discoveries: 'discoveries',
} as const;

export type PipelineTab = (typeof PipelineTab)[keyof typeof PipelineTab];
