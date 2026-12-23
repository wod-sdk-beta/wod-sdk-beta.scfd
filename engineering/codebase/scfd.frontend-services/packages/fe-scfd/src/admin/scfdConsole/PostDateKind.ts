/** Defines which of a post's dates a pill shows. */
export const PostDateKind = {
  /** Refers to the date the post was published. */
  Posted: 'posted',
  /** Refers to the date the post was collected. */
  Collected: 'collected',
  /** Refers to the date the post was last updated. */
  Updated: 'updated',
  /** Refers to the date the post went gone at its source. */
  Removed: 'removed',
  /** Refers to the date a listing becomes available. */
  Available: 'available',
} as const;

export type PostDateKind = (typeof PostDateKind)[keyof typeof PostDateKind];
