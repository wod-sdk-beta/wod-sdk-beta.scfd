/** Defines what a subscription's filter key selects. */
export const SelectionKind = {
  /** Refers to a tag. */
  Tag: 'tag',
  /** Refers to a keyword. */
  Keyword: 'keyword',
} as const;

export type SelectionKind = (typeof SelectionKind)[keyof typeof SelectionKind];
