/** Defines the state filters of the Sources page. */
export const SourcesFilter = {
  /** Refers to every source. */
  All: 'all',
  /** Refers to the sources collecting now. */
  Collecting: 'collecting',
  /** Refers to the sources needing attention. */
  NeedsAttention: 'needsAttention',
  /** Refers to the healthy sources, idle between runs. */
  Healthy: 'healthy',
  /** Refers to the sources that are manual or disabled. */
  Idle: 'idle',
} as const;

export type SourcesFilter = (typeof SourcesFilter)[keyof typeof SourcesFilter];
