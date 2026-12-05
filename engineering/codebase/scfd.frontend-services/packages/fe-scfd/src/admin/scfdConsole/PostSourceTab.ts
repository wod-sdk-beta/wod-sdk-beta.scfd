/**
 * Defines the tabs of a source's page, each its own place: Posts shows what the source gave, Processed what the AI made of it.
 */
export const PostSourceTab = {
  /** Refers to the overview tab. */
  Overview: 'overview',
  /** Refers to the posts tab. */
  Posts: 'posts',
  /** Refers to the processed tab. */
  Processed: 'processed',
  /** Refers to the pipelines tab. */
  Pipelines: 'pipelines',
  /** Refers to the runs tab. */
  Runs: 'runs',
  /** Refers to the settings tab. */
  Settings: 'settings',
} as const;

export type PostSourceTab = (typeof PostSourceTab)[keyof typeof PostSourceTab];
