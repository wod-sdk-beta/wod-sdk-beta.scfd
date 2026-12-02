/** Defines the knob side. */
export const KnobSide = {
  /** Refers to the start side. */
  Start: 'start',
  /** Refers to the end side. */
  End: 'end',
} as const;

export type KnobSide = (typeof KnobSide)[keyof typeof KnobSide];
