/** Defines the timestamps the post page lists for a post's source link. */
export const PostTimestampKey = {
  /** Refers to when the post was published. */
  Published: 'published',
  /** Refers to when SCFD first saw the post. */
  FirstSeen: 'firstSeen',
  /** Refers to when the post was last captured. */
  LastCaptured: 'lastCaptured',
  /** Refers to when the post was last checked. */
  LastChecked: 'lastChecked',
  /** Refers to when the post went gone at its source. */
  Removed: 'removed',
} as const;

export type PostTimestampKey = (typeof PostTimestampKey)[keyof typeof PostTimestampKey];
