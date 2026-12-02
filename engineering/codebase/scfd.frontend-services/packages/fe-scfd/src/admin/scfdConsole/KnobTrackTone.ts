/** Defines the knob track tone. */
export const KnobTrackTone = {
  /** Refers to the on tone. */
  On: 'on',
  /** Refers to the neutral tone. */
  Neutral: 'neutral',
  /** Refers to the off tone. */
  Off: 'off',
  /** Refers to the danger tone. */
  Danger: 'danger',
} as const;

export type KnobTrackTone = (typeof KnobTrackTone)[keyof typeof KnobTrackTone];
