/** Defines the filters of the Pipelines page. */
export const PipelinesFilter = {
  /** Refers to every section. */
  All: 'all',
  /** Refers to the sections with a run in flight. */
  Active: 'active',
  /** Refers to the sections needing an operator's attention. */
  Attention: 'attention',
} as const;

export type PipelinesFilter = (typeof PipelinesFilter)[keyof typeof PipelinesFilter];
