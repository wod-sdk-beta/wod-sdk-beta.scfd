/** Defines why a source needs attention on Home. */
export const AttentionReasonKey = {
  /** Refers to a source state that blocks reading. */
  State: 'state',
  /** Refers to a reading pause. */
  Paused: 'paused',
  /** Refers to consecutive failed runs. */
  Failures: 'failures',
} as const;

export type AttentionReasonKey = (typeof AttentionReasonKey)[keyof typeof AttentionReasonKey];
