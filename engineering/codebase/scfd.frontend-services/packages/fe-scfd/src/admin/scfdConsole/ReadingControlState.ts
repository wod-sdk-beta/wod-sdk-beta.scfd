/** Defines the reading control state. */
export const ReadingControlState = {
  /** Refers to the on state. */
  On: 'on',
  /** Refers to the off state. */
  Off: 'off',
  /** Refers to the failed state. */
  Failed: 'failed',
  /** Refers to the disabled state. */
  Disabled: 'disabled',
} as const;

export type ReadingControlState = (typeof ReadingControlState)[keyof typeof ReadingControlState];
