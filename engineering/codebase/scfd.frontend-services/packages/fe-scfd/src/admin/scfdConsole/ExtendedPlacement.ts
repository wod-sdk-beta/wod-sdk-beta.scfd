/** Defines the Floating UI placements the SDK's `Placement` set names no member for. */
export const ExtendedPlacement = {
  /** Refers to placement above the target, aligned to its end. */
  TopEnd: 'top-end',
  /** Refers to placement below the target, aligned to its start. */
  BottomStart: 'bottom-start',
} as const;

export type ExtendedPlacement = (typeof ExtendedPlacement)[keyof typeof ExtendedPlacement];
