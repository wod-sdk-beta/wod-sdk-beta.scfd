/** Defines how far a loaded list has got: loading, ready, unavailable, or kept stale after a failed refresh. */
export const ReadState = {
  /** Refers to the loading state. */
  Loading: 'loading',
  /** Refers to the ready state. */
  Ready: 'ready',
  /** Refers to the unavailable state. */
  Unavailable: 'unavailable',
  /** Refers to the stale state. */
  Stale: 'stale',
  /** Refers to the missing state. */
  Missing: 'missing',
} as const;

export type ReadState = (typeof ReadState)[keyof typeof ReadState];
