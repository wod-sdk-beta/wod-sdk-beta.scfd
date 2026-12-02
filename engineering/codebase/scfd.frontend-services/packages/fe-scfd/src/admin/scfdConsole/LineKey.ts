/** Defines the line of an extraction summary. */
export const LineKey = {
  /** Refers to the name and edition line. */
  Name: 'name',
  /** Refers to the dates line. */
  Dates: 'dates',
  /** Refers to the place line. */
  Place: 'place',
  /** Refers to the format, access and prices line. */
  Terms: 'terms',
  /** Refers to the event languages line. */
  Languages: 'languages',
} as const;

export type LineKey = (typeof LineKey)[keyof typeof LineKey];
