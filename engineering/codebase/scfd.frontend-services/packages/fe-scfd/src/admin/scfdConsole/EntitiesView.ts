/** Defines the entities view. */
export const EntitiesView = {
  /** Refers to the list view. */
  List: 'list',
  /** Refers to the calendar view. */
  Calendar: 'calendar',
} as const;

export type EntitiesView = (typeof EntitiesView)[keyof typeof EntitiesView];
