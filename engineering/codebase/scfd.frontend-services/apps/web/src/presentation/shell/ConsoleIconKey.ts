import type { ConsoleIconName } from './ConsoleIcon.vue';

/** Defines the keys of the console icon table; `satisfies` keeps each one a real icon. */
export const ConsoleIconKey = {
  /** Refers to the home icon. */
  Home: 'home',
  /** Refers to the sources icon. */
  Sources: 'sources',
  /** Refers to the available icon. */
  Available: 'available',
  /** Refers to the pipelines icon. */
  Pipelines: 'pipelines',
  /** Refers to the subjects icon. */
  Subjects: 'subjects',
  /** Refers to the publisher icon. */
  Publisher: 'publisher',
  /** Refers to the subscribers icon. */
  Subscribers: 'subscribers',
  /** Refers to the access icon. */
  Access: 'access',
  /** Refers to the media icon. */
  Media: 'media',
  /** Refers to the panel icon. */
  Panel: 'panel',
  /** Refers to the cards icon. */
  Cards: 'cards',
  /** Refers to the rows icon. */
  Rows: 'rows',
  /** Refers to the more icon. */
  More: 'more',
} as const satisfies Record<string, ConsoleIconName>;

export type ConsoleIconKey = (typeof ConsoleIconKey)[keyof typeof ConsoleIconKey];
