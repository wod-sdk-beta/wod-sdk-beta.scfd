/** Defines what a listing card's price states. */
export const CardPriceKind = {
  /** Refers to one exact amount in a known currency. */
  Amount: 'amount',
  /** Refers to a price stated with no number. */
  Negotiable: 'negotiable',
} as const;

export type CardPriceKind = (typeof CardPriceKind)[keyof typeof CardPriceKind];
