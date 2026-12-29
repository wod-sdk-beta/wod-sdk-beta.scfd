/** Defines the resources the demo API serves, the second segment of a path. */
export const DemoResource = {
  /** Refers to the subjects resource. */
  Subjects: 'subjects',
  /** Refers to the hosts resource. */
  Hosts: 'hosts',
  /** Refers to the pipelines resource. */
  Pipelines: 'pipelines',
  /** Refers to the content-publishers resource. */
  ContentPublishers: 'content-publishers',
  /** Refers to the posts resource. */
  Posts: 'posts',
  /** Refers to the runs resource. */
  Runs: 'runs',
  /** Refers to the settings resource. */
  Settings: 'settings',
  /** Refers to the content-sources resource. */
  ContentSources: 'content-sources',
  /** Refers to the subscriptions resource. */
  Subscriptions: 'subscriptions',
  /** Refers to the tenants resource. */
  Tenants: 'tenants',
} as const;

export type DemoResource = (typeof DemoResource)[keyof typeof DemoResource];

/** Defines the fixed items a demo resource names in its third segment. */
export const DemoItem = {
  /** Refers to the calendar item. */
  Calendar: 'calendar',
  /** Refers to the catalog item. */
  Catalog: 'catalog',
  /** Refers to the events item. */
  Events: 'events',
  /** Refers to the overview item. */
  Overview: 'overview',
  /** Refers to the content-source-images item. */
  ContentSourceImages: 'content-source-images',
} as const;

export type DemoItem = (typeof DemoItem)[keyof typeof DemoItem];

/** Defines the path segments the demo API reads after an item, and its root. */
export const DemoSegment = {
  /** Refers to the api segment. */
  Api: 'api',
  /** Refers to the audit segment. */
  Audit: 'audit',
  /** Refers to the cancel segment. */
  Cancel: 'cancel',
  /** Refers to the capabilities segment. */
  Capabilities: 'capabilities',
  /** Refers to the discoveries segment. */
  Discoveries: 'discoveries',
  /** Refers to the events segment. */
  Events: 'events',
  /** Refers to the pause segment. */
  Pause: 'pause',
  /** Refers to the posts segment. */
  Posts: 'posts',
  /** Refers to the processed segment. */
  Processed: 'processed',
  /** Refers to the processing segment. */
  Processing: 'processing',
  /** Refers to the query segment. */
  Query: 'query',
  /** Refers to the reading segment. */
  Reading: 'reading',
  /** Refers to the revisions segment. */
  Revisions: 'revisions',
  /** Refers to the steps segment. */
  Steps: 'steps',
  /** Refers to the runs segment. */
  Runs: 'runs',
  /** Refers to the stages segment. */
  Stages: 'stages',
  /** Refers to the summary segment. */
  Summary: 'summary',
} as const;

export type DemoSegment = (typeof DemoSegment)[keyof typeof DemoSegment];

/** Defines the HTTP methods the demo API answers. */
export const DemoHttpMethod = {
  /** Refers to the get method. */
  Get: 'GET',
  /** Refers to the post method. */
  Post: 'POST',
  /** Refers to the put method. */
  Put: 'PUT',
} as const;

export type DemoHttpMethod = (typeof DemoHttpMethod)[keyof typeof DemoHttpMethod];
