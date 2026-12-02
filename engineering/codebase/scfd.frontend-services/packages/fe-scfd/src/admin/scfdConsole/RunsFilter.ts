/** Defines the filters of a source's run list besides one pipeline. */
export const RunsFilter = {
  /** Refers to every run. */
  All: 'all',
  /** Refers to the runs needing an operator's attention. */
  Attention: 'attention',
} as const;

export type RunsFilter = (typeof RunsFilter)[keyof typeof RunsFilter];
