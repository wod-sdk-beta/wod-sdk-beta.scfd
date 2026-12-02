/**
 * Defines the phase a `useLoadMore` read fails in: `head` refreshes the first page, `next` loads the following one.
 * The SDK exports only the `'head' | 'next'` type and no member, so this const mirrors it.
 */
export const LoadMorePhase = {
  /** Refers to the read that refreshes the first page. */
  Head: 'head',
  /** Refers to the read that loads the following page. */
  Next: 'next',
} as const;

export type LoadMorePhase = (typeof LoadMorePhase)[keyof typeof LoadMorePhase];
