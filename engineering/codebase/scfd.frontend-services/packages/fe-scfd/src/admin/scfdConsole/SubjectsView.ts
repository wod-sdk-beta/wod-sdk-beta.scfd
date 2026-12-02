/** Defines the subjects view. */
export const SubjectsView = {
  /** Refers to the list view. */
  List: 'list',
  /** Refers to the calendar view. */
  Calendar: 'calendar',
} as const;

export type SubjectsView = (typeof SubjectsView)[keyof typeof SubjectsView];
