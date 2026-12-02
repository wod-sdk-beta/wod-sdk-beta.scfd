/** Defines the check choice. */
export const CheckChoice = {
  /** Refers to the off choice. */
  Off: 'off',
  /** Refers to the daily choice. */
  Daily: 'daily',
  /** Refers to the weekly choice. */
  Weekly: 'weekly',
} as const;

export type CheckChoice = (typeof CheckChoice)[keyof typeof CheckChoice];
