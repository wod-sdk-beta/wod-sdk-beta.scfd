/** Defines the knob tone. */
export const KnobTone = {
  /** Refers to the soft tone. */
  Soft: 'soft',
  /** Refers to the solid tone. */
  Solid: 'solid',
  /** Refers to the outline tone. */
  Outline: 'outline',
  /** Refers to the off tone. */
  Off: 'off',
  /** Refers to the stop tone. */
  Stop: 'stop',
  /** Refers to the danger tone. */
  Danger: 'danger',
} as const;

export type KnobTone = (typeof KnobTone)[keyof typeof KnobTone];
