/** Defines how far a read has got: loading, ready, failed, kept stale after a failed refresh, or without a value. */
export const ReadState = {
  /** Refers to the loading state. */
  Loading: 'loading',
  /** Refers to the ready state. */
  Ready: 'ready',
  /** Refers to a failed read with no earlier value to show. */
  Unavailable: 'unavailable',
  /** Refers to a failed read whose last good value stays on screen. */
  Stale: 'stale',
  /** Refers to a read that has nothing to read: the server has no such value, or does not report it. */
  Missing: 'missing',
} as const;

export type ReadState = (typeof ReadState)[keyof typeof ReadState];
