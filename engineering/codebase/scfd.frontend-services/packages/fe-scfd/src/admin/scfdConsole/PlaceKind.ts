/** Defines the kinds of place a console panel can link to. */
export const PlaceKind = {
  /** Refers to the home place. */
  Home: 'home',
  /** Refers to the sources place. */
  Sources: 'sources',
  /** Refers to the available place. */
  Available: 'available',
  /** Refers to the source place. */
  Source: 'source',
  /** Refers to the pipelines place. */
  Pipelines: 'pipelines',
  /** Refers to the pipeline place. */
  Pipeline: 'pipeline',
  /** Refers to the subjects place. */
  Subjects: 'subjects',
  /** Refers to the subject place. */
  Subject: 'subject',
  /** Refers to the subscribers place. */
  Subscribers: 'subscribers',
  /** Refers to the access place. */
  Access: 'access',
} as const;

export type PlaceKind = (typeof PlaceKind)[keyof typeof PlaceKind];
